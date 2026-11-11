using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

public class DuelNetworkManager : NetworkBehaviour
{
    public static DuelNetworkManager Instance;

    public NetworkVariable<GameState> currentGameState = new NetworkVariable<GameState>(GameState.Lobby);
    public NetworkVariable<int> hostScore = new NetworkVariable<int>(0);
    public NetworkVariable<int> clientScore = new NetworkVariable<int>(0);

    [Header("UI Reinicio y Búsqueda")]
    [SerializeField] private GameObject restartButtonUI;
    [SerializeField] private GameObject cancelSearchButtonUI; // Botón de cancelar búsqueda

    [Header("Audio de Señal y Tensión")]
    [SerializeField] private AudioClip readyToShootSFX; // Audio de campana o pitido cuando se puede disparar
    [SerializeField] private AudioClip westernMusicSFX; // Música típica de tensión de vaqueros
    [SerializeField] private AudioClip foulSFX;         // Sonido de falta / disparo antes de tiempo
    [Tooltip("Segundos desde que inicia la animación de falta hasta el golpe de la patada en la arena.")]
    [SerializeField] private float foulSoundDelay = 0.8f; // Delay para sincronizar con la patada a la arena
    [Range(0f, 1f)]
    [SerializeField] private float foulSoundVolume = 1f;
    [SerializeField] private AudioSource managerAudio;    // Un AudioSource dedicado en el Manager

    [Header("Reglas de Disparo")]
    [Tooltip("Tiempo máximo que el servidor espera el disparo del rival antes de resolver la ronda. " +
             "Debe alcanzar para que el paquete del disparo viaje por la red.")]
    [SerializeField, Range(0.1f, 1f)] private float shotWaitWindow = 0.5f;
    [Tooltip("Margen fijo extra a favor del cliente (además de la compensación por latencia). " +
             "0 = sin margen fijo; los empates siguen siendo del cliente.")]
    [SerializeField, Range(0f, 0.5f)] private float clientAdvantage = 0f;
    [Tooltip("Compensa la latencia del cliente: se suma al tiempo del host lo que tarda el disparo " +
             "del cliente en llegar al servidor.")]
    [SerializeField] private bool compensateClientLatency = true;
    [Tooltip("Cuánta latencia se compensa. 1 = la mitad del ping (ida cliente→host); 0 = nada.")]
    [SerializeField, Range(0f, 2f)] private float clientLatencyFactor = 1f;
    [Tooltip("Tope máximo de compensación por latencia, para evitar valores absurdos si el ping se dispara.")]
    [SerializeField, Range(0f, 1f)] private float maxClientLatencyCompensation = 0.25f;
    [Tooltip("Por debajo de este tiempo de reacción el disparo es humanamente imposible y cuenta como falta. " +
             "Se aplica igual al host y al cliente.")]
    [SerializeField, Range(0.02f, 0.2f)] private float minHumanReaction = 0.08f;

    public enum GameState
    {
        Lobby,
        FaceToFace,
        BackToBack,
        WalkingAway,
        ReadyToShoot,
        RoundEnded,
        GameEnded
    }

    private double _drawTimestamp;
    private readonly List<PlayerController> _activePlayers = new List<PlayerController>();

    // Diccionario en el servidor para almacenar el mejor tiempo de cada jugador
    private readonly Dictionary<ulong, float> _bestReactionTimes = new Dictionary<ulong, float>();

    // Medición de reacción en cada dispositivo, con margen a favor del cliente al resolver la ronda
    public double LocalDrawSignalTime { get; private set; } = 0;
    private readonly Dictionary<ulong, float> _roundShots = new Dictionary<ulong, float>();
    private Coroutine _shotEvaluationCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
            if (transport != null)
            {
                transport.ConnectionData.Address = "0.0.0.0";
            }

            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        }

        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
        }

        if (restartButtonUI != null)
        {
            restartButtonUI.SetActive(false);
        }

        // --- Al iniciar, si estamos en Lobby esperando rival, mostramos el botón de cancelar ---
        if (cancelSearchButtonUI != null)
        {
            cancelSearchButtonUI.SetActive(true);
        }

        // Si no asignaste el managerAudio en el Inspector, lo intentamos obtener automáticamente
        if (managerAudio == null)
        {
            managerAudio = GetComponent<AudioSource>();
            if (managerAudio == null)
            {
                managerAudio = gameObject.AddComponent<AudioSource>();
            }
        }
    }

    public override void OnNetworkDespawn()
    {
        StopAllDuelAudio();

        if (NetworkManager.Singleton != null)
        {
            if (IsServer)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            }
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }
    }

    private void OnClientDisconnected(ulong clientId)
    {
        Debug.Log($"[DuelNetworkManager] Desconexión detectada del cliente {clientId}. Deteniendo inmediatamente todos los sonidos del enfrentamiento.");
        StopAllDuelAudio();
    }

    /// <summary>
    /// Detiene de forma forzada e inmediata toda la música, corrutinas y efectos de sonido del enfrentamiento
    /// (música de tensión, campana, sonido de falta, pasos y quejidos de todos los jugadores).
    /// </summary>
    public void StopAllDuelAudio()
    {
        if (_shotEvaluationCoroutine != null)
        {
            StopCoroutine(_shotEvaluationCoroutine);
            _shotEvaluationCoroutine = null;
        }
        _roundShots.Clear();
        LocalDrawSignalTime = 0;

        StopAllCoroutines();

        if (managerAudio != null)
        {
            managerAudio.Stop();
            managerAudio.loop = false;
            managerAudio.clip = null;
        }

        foreach (var p in _activePlayers)
        {
            if (p != null)
            {
                p.StopAllAudio();
            }
        }

        // Respaldo para cualquier otro PlayerController en la escena
        PlayerController[] allPlayers = FindObjectsByType<PlayerController>(FindObjectsInactive.Include);
        foreach (var p in allPlayers)
        {
            if (p != null)
            {
                p.StopAllAudio();
            }
        }
    }

    private void OnDisable()
    {
        StopAllDuelAudio();
    }

    public void RegisterPlayer(PlayerController player)
    {
        if (!_activePlayers.Contains(player))
        {
            _activePlayers.Add(player);
        }
    }

    public void UnregisterPlayer(PlayerController player)
    {
        if (_activePlayers.Contains(player))
        {
            _activePlayers.Remove(player);
        }
    }

    public void ForceResetToLobbyState()
    {
        StopAllDuelAudio();
        _roundShots.Clear();
        LocalDrawSignalTime = 0;
        if (_shotEvaluationCoroutine != null)
        {
            StopCoroutine(_shotEvaluationCoroutine);
            _shotEvaluationCoroutine = null;
        }

        if (IsServer)
        {
            currentGameState.Value = GameState.Lobby;
            hostScore.Value = 0;
            clientScore.Value = 0;
        }
        _bestReactionTimes.Clear();
        _activePlayers.Clear();
    }

    private void OnClientConnected(ulong clientId)
    {
        if (IsServer && NetworkManager.Singleton.ConnectedClients.Count == 2)
        {
            if (currentGameState.Value != GameState.Lobby) return;

            hostScore.Value = 0;
            clientScore.Value = 0;
            _bestReactionTimes.Clear();
            StartCoroutine(StartDuelSequence());
        }
    }

    public IEnumerator StartDuelSequence()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || !NetworkManager.Singleton.IsListening)
        {
            yield break;
        }

        if (currentGameState.Value == GameState.GameEnded) yield break;

        // Limpieza de disparos y temporizadores de la ronda anterior
        _roundShots.Clear();
        LocalDrawSignalTime = 0;
        if (_shotEvaluationCoroutine != null)
        {
            StopCoroutine(_shotEvaluationCoroutine);
            _shotEvaluationCoroutine = null;
        }

        // --- OCULTAR EL BOTÓN DE CANCELAR PARA TODOS CUANDO COMIENZA LA DUELA ---
        HideCancelButtonClientRpc();
        // ------------------------------------------------------------------------

        ResetAllPlayersClientRpc();

        UpdateStatusTextClientRpc(string.Empty);

        yield return new WaitForSeconds(0.2f);

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) yield break;
        if (currentGameState.Value == GameState.GameEnded) yield break;

        int currentRound = hostScore.Value + clientScore.Value + 1;

        // Fase 1: Cara a Cara
        currentGameState.Value = GameState.FaceToFace;
        UpdateStatusTextClientRpc($"RONDA {currentRound} - ¡CARA A CARA!");
        TriggerAnimationAllClientsClientRpc("Start_FaceToFace");

        // Arrancamos la música de tensión para todos los clientes al iniciar la secuencia
        PlayWesternMusicClientRpc();

        yield return new WaitForSeconds(2.5f);

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) yield break;
        if (currentGameState.Value == GameState.GameEnded) yield break;

        // Fase 2: Espalda con Espalda
        currentGameState.Value = GameState.BackToBack;
        UpdateStatusTextClientRpc("¡ESPALDA CON ESPALDA!");
        TriggerAnimationAllClientsClientRpc("Anim_BackToBack");
        yield return new WaitForSeconds(3f);

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) yield break;
        if (currentGameState.Value == GameState.GameEnded) yield break;

        // Fase 3: Alejándose
        currentGameState.Value = GameState.WalkingAway;
        UpdateStatusTextClientRpc("ALEJÁNDOSE... (¡NO DISPARES!)");
        TriggerAnimationAllClientsClientRpc("Anim_WalkingAway");
        yield return new WaitForSeconds(4f);

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) yield break;
        if (currentGameState.Value == GameState.GameEnded) yield break;

        // Fase 4: Espera aleatoria antes de la señal verde
        float randomDelay = Random.Range(2f, 5f);
        yield return new WaitForSeconds(randomDelay);

        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) yield break;
        if (currentGameState.Value == GameState.GameEnded) yield break;

        // Fase 5: ¡Disparen!
        currentGameState.Value = GameState.ReadyToShoot;
        // Agendamos la señal 150 ms en el futuro para que el paquete de red viaje al cliente
        // y ambos jugadores vean el texto "¡DISPARAN!" y escuchen la campana en el mismo milisegundo exacto
        double scheduledDrawTime = NetworkManager.Singleton.ServerTime.Time + 0.15;
        _drawTimestamp = scheduledDrawTime;
        TriggerDrawClientRpc(scheduledDrawTime);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void SubmitShotServerRpc(float reactionTime, RpcParams rpcParams = default)
    {
        ulong playerId = rpcParams.Receive.SenderClientId;

        Debug.Log($"[Duel] Disparo recibido de {playerId} " +
                  $"({(playerId == NetworkManager.ServerClientId ? "host" : "cliente")}): " +
                  $"{reactionTime:F3}s | estado: {currentGameState.Value}");

        if (currentGameState.Value == GameState.RoundEnded || currentGameState.Value == GameState.GameEnded || currentGameState.Value == GameState.Lobby)
        {
            return;
        }

        // Falta / Disparo antes de tiempo (se adelantó a la señal o disparó caminando)
        if (currentGameState.Value == GameState.WalkingAway || reactionTime <= 0f)
        {
            ResolveFoul(playerId);
            return;
        }

        // Disparo legal durante ReadyToShoot
        if (currentGameState.Value == GameState.ReadyToShoot)
        {
            // Un tiempo menor al reflejo humano posible solo puede venir de un cliente manipulado.
            // La validación es simétrica: se aplica igual al host y al cliente.
            if (reactionTime < minHumanReaction)
            {
                ResolveFoul(playerId);
                return;
            }

            if (!_roundShots.ContainsKey(playerId))
            {
                _roundShots[playerId] = reactionTime;
            }

            if (!_bestReactionTimes.ContainsKey(playerId) || reactionTime < _bestReactionTimes[playerId])
            {
                _bestReactionTimes[playerId] = reactionTime;
            }

            int expectedShots = Mathf.Max(1, NetworkManager.Singleton.ConnectedClients.Count);

            // Si ambos jugadores ya enviaron sus disparos, evaluamos inmediatamente sin ninguna espera
            if (_roundShots.Count >= expectedShots)
            {
                if (_shotEvaluationCoroutine != null)
                {
                    StopCoroutine(_shotEvaluationCoroutine);
                    _shotEvaluationCoroutine = null;
                }
                EvaluateRoundWinner();
            }
            else if (_shotEvaluationCoroutine == null)
            {
                // Ventana para que llegue el disparo del rival. Si el primero en disparar fue el host,
                // se le suma el margen del cliente para que su paquete tenga tiempo extra de llegar.
                float window = shotWaitWindow;
                if (playerId == NetworkManager.ServerClientId)
                {
                    window += Mathf.Max(clientAdvantage, GetClientLatencyCompensation(GetRivalClientId(playerId)));
                }

                _shotEvaluationCoroutine = StartCoroutine(WaitForRivalShotRoutine(window));
            }
        }
    }

    /// <summary>
    /// Resuelve una falta: disparo antes de la señal, disparando caminando o con un tiempo
    /// de reacción humanamente imposible. Gana el rival del infractor.
    /// </summary>
    private void ResolveFoul(ulong offenderId)
    {
        if (currentGameState.Value == GameState.RoundEnded ||
            currentGameState.Value == GameState.GameEnded ||
            currentGameState.Value == GameState.Lobby)
        {
            return;
        }

        currentGameState.Value = GameState.RoundEnded;

        if (_shotEvaluationCoroutine != null)
        {
            StopCoroutine(_shotEvaluationCoroutine);
            _shotEvaluationCoroutine = null;
        }
        StopAllCoroutines();

        ProcessRoundWinner(GetRivalClientId(offenderId), true, offenderId);
    }

    private IEnumerator WaitForRivalShotRoutine(float window)
    {
        yield return new WaitForSeconds(window);
        _shotEvaluationCoroutine = null;
        EvaluateRoundWinner();
    }

    private void EvaluateRoundWinner()
    {
        if (currentGameState.Value != GameState.ReadyToShoot) return;
        currentGameState.Value = GameState.RoundEnded;

        if (_shotEvaluationCoroutine != null)
        {
            StopCoroutine(_shotEvaluationCoroutine);
            _shotEvaluationCoroutine = null;
        }

        ulong hostId = NetworkManager.ServerClientId;
        ulong clientId = GetRivalClientId(hostId);

        bool hostShot = _roundShots.TryGetValue(hostId, out float hostTime);
        bool clientShot = _roundShots.TryGetValue(clientId, out float clientTime);
        float latencyCompensation = GetClientLatencyCompensation(clientId);

        Debug.Log($"[Duel] Reacción Host: {(hostShot ? hostTime.ToString("F3") : "sin disparo")} s | " +
                  $"Reacción Cliente: {(clientShot ? clientTime.ToString("F3") : "sin disparo")} s | " +
                  $"Latencia cliente: {latencyCompensation:F3} s | " +
                  $"Margen fijo cliente: {clientAdvantage:F3} s");

        if (!hostShot && !clientShot) return;

        // Si solo disparó uno, gana ese (el otro no llegó a disparar).
        if (clientShot && !hostShot)
        {
            ProcessRoundWinner(clientId, false, 0, clientTime);
            return;
        }
        if (hostShot && !clientShot)
        {
            ProcessRoundWinner(hostId, false, 0, hostTime);
            return;
        }

        // Al tiempo del host se le suma lo que tarda el disparo del cliente en llegar al servidor,
        // así la comparación depende de la latencia real en vez de un margen fijo.
        float hostEffectiveTime = hostTime + latencyCompensation;

        // Ventaja del cliente: gana si está dentro del margen, y todo empate es suyo.
        if (clientTime <= hostEffectiveTime + clientAdvantage)
        {
            ProcessRoundWinner(clientId, false, 0, clientTime);
        }
        else
        {
            ProcessRoundWinner(hostId, false, 0, hostTime);
        }
    }

    /// <summary>
    /// Tiempo estimado que tarda el disparo del cliente en llegar al servidor (ida).
    /// Se calcula con la mitad del ping medido por el transporte y se suma al tiempo del host.
    /// </summary>
    private float GetClientLatencyCompensation(ulong clientId)
    {
        if (!compensateClientLatency || clientLatencyFactor <= 0f) return 0f;    

        if (!NetworkManager.Singleton.ConnectedClients.ContainsKey(clientId)) return 0f;

        var transport = NetworkManager.Singleton.NetworkConfig.NetworkTransport;
        if (transport == null) return 0f;

        float rttMs = transport.GetCurrentRtt(clientId);
        float oneWaySeconds = (rttMs * 0.5f) / 1000f;

        return Mathf.Clamp(oneWaySeconds * clientLatencyFactor, 0f, maxClientLatencyCompensation);
    }

    private ulong GetRivalClientId(ulong clientId)
    {
        foreach (var id in NetworkManager.Singleton.ConnectedClientsIds)
        {
            if (id != clientId) return id;
        }
        return clientId;
    }

    private void ProcessRoundWinner(ulong winnerId, bool isFoul, ulong offenderId = 0, float reactionTime = 0f)
    {
        if (currentGameState.Value == GameState.GameEnded) return;

        // --- FORZAR LA PARADA DE MÚSICA EN TODOS LOS CLIENTES ---
        StopMusicClientRpc();
        // --------------------------------------------------------

        // Reproducir el disparo y fogonazo en todos los clientes para que ambos lo escuchen
        ulong shooterId = isFoul ? offenderId : winnerId;
        PlayGunshotClientRpc(shooterId);

        // El rival del ganador es quien recibe la animación de muerte.
        ulong loserId = GetRivalClientId(winnerId);

        if (winnerId == NetworkManager.ServerClientId)
            hostScore.Value++;
        else
            clientScore.Value++;

        bool isMatchOver = (hostScore.Value >= 2 || clientScore.Value >= 2);

        if (isMatchOver)
        {
            currentGameState.Value = GameState.GameEnded;

            if (isFoul)
            {
                AnnounceFoulClientRpc(offenderId, winnerId, hostScore.Value, clientScore.Value);
                PlayTargetAnimationClientRpc(offenderId, "Anim_Foul_Disqualified");
                StartCoroutine(EndGameSequence(winnerId));
            }
            else
            {
                PlayTargetAnimationClientRpc(winnerId, "Anim_FastDraw_Shoot");
                PlayTargetAnimationClientRpc(loserId, "Anim_GetShot_Death");

                StartCoroutine(DelayedEndGameSequence(winnerId, hostScore.Value, clientScore.Value, reactionTime));
            }
        }
        else
        {
            if (isFoul)
            {
                AnnounceFoulClientRpc(offenderId, winnerId, hostScore.Value, clientScore.Value);
                PlayTargetAnimationClientRpc(offenderId, "Anim_Foul_Disqualified");
                StartCoroutine(DelayedNextRoundRoutine());
            }
            else
            {
                PlayTargetAnimationClientRpc(winnerId, "Anim_FastDraw_Shoot");
                PlayTargetAnimationClientRpc(loserId, "Anim_GetShot_Death");

                StartCoroutine(DelayedRoundResolutionRoutine(winnerId, hostScore.Value, clientScore.Value, reactionTime));
            }
        }
    }

    private IEnumerator DelayedRoundResolutionRoutine(ulong winnerId, int hScore, int cScore, float reactionTime)
    {
        yield return new WaitForSeconds(1.5f);

        AnnounceRoundWinnerClientRpc(winnerId, hScore, cScore, reactionTime);

        // El quejido se agenda a los 2 s del disparo y dura 1,73 s (termina a los 3,73 s).
        // Esperamos 3 s más para que la ronda nueva no resetee al jugador con el audio
        // todavía sonando (eso cortaba el final y sonaba a "trabado").
        yield return new WaitForSeconds(3f);

        if (currentGameState.Value == GameState.GameEnded) yield break;

        StartCoroutine(StartDuelSequence());
    }

    private IEnumerator DelayedEndGameSequence(ulong matchWinnerId, int hScore, int cScore, float reactionTime)
    {
        StopMusicClientRpc(); // Refuerzo extra

        yield return new WaitForSeconds(1.5f);

        AnnounceRoundWinnerClientRpc(matchWinnerId, hScore, cScore, reactionTime);
        FreezeAllPlayersCompletelyClientRpc();
        HideGameplayElementsClientRpc();

        float hostBest = GetBestTimeForClient(NetworkManager.ServerClientId);
        float clientBest = GetBestTimeForOtherThan(NetworkManager.ServerClientId);

        AnnounceMatchWinnerClientRpc(matchWinnerId, hostBest, clientBest);
    }

    private IEnumerator DelayedNextRoundRoutine()
    {
        yield return new WaitForSeconds(3.5f);

        if (currentGameState.Value == GameState.GameEnded) yield break;

        StartCoroutine(StartDuelSequence());
    }

    private IEnumerator EndGameSequence(ulong matchWinnerId)
    {
        StopMusicClientRpc(); // Refuerzo extra

        yield return new WaitForSeconds(1.5f);

        HideGameplayElementsClientRpc();

        float hostBest = GetBestTimeForClient(NetworkManager.ServerClientId);
        float clientBest = GetBestTimeForOtherThan(NetworkManager.ServerClientId);

        AnnounceMatchWinnerClientRpc(matchWinnerId, hostBest, clientBest);
    }

    private void ReturnToMainMenuForAll()
    {
        if (IsServer)
        {
            // ClientsAndHost ya incluye al host, así que no lanzamos la rutina dos veces.
            ReturnToMainMenuClientRpc();
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ReturnToMainMenuClientRpc()
    {
        StartCoroutine(ShutdownAndLoadMenuRoutine());
    }

    private IEnumerator ShutdownAndLoadMenuRoutine()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetQuittingLocally(true);
        }

        // --- Detenemos y limpiamos el audio en todos los clientes al ir al menú ---
        StopAllDuelAudio();
        if (IsServer)
        {
            StopMusicClientRpc();
        }
        if (managerAudio != null)
        {
            managerAudio.clip = null;
        }
        // -------------------------------------------------------------------------

        if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsConnectedClient || NetworkManager.Singleton.IsListening))
        {
            NetworkManager.Singleton.Shutdown();

            while (NetworkManager.Singleton != null && NetworkManager.Singleton.ShutdownInProgress)
            {
                yield return null;
            }
        }

        // Regresamos al menú principal directamente sin recargar la escena
        // para evitar que NetworkManager se duplique en DontDestroyOnLoad (DDOL)
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ReturnToMainMenuLocal();
        }
        else
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(0);
        }
    }

    private float GetBestTimeForClient(ulong clientId)
    {
        if (_bestReactionTimes.TryGetValue(clientId, out float time))
            return time;
        return 0f;
    }

    private float GetBestTimeForOtherThan(ulong serverId)
    {
        foreach (var kvp in _bestReactionTimes)
        {
            if (kvp.Key != serverId)
                return kvp.Value;
        }
        return 0f;
    }

    public void OnClick_RestartMatch()
    {
        if (IsServer)
        {
            RestartMatchServer();
        }
        else
        {
            RequestRestartMatchServerRpc();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestRestartMatchServerRpc()
    {
        RestartMatchServer();
    }

    private void RestartMatchServer()
    {
        HideRestartUIButtonClientRpc();
        hostScore.Value = 0;
        clientScore.Value = 0;
        _bestReactionTimes.Clear();
        currentGameState.Value = GameState.Lobby;
        ResetAllPlayersClientRpc();
        StartCoroutine(StartDuelSequence());
    }

    public void OnClick_CancelSearch()
    {
        StopAllDuelAudio();
        if (IsServer)
        {
            StopMusicClientRpc(); // Asegurar silencio al cancelar búsqueda
        }

        foreach (var p in _activePlayers)
        {
            if (p != null && p.IsOwner)
            {
                p.gameObject.SetActive(false);
            }
        }

        if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsClient || NetworkManager.Singleton.IsServer))
        {
            NetworkManager.Singleton.Shutdown();
        }

        if (cancelSearchButtonUI != null)
        {
            cancelSearchButtonUI.SetActive(false);
        }

        // Regresamos al menú principal directamente sin recargar la escena
        // para evitar que NetworkManager se duplique en DontDestroyOnLoad (DDOL)
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ReturnToMainMenuLocal();
        }
        else
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(0);
        }
    }

    public void StopLocalMusic()
    {
        if (managerAudio != null)
        {
            managerAudio.Stop();
            managerAudio.loop = false;
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void StopMusicClientRpc()
    {
        StopLocalMusic();
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void HideCancelButtonClientRpc()
    {
        if (cancelSearchButtonUI != null)
        {
            cancelSearchButtonUI.SetActive(false);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ResetAllPlayersClientRpc()
    {
        // Reinicia la referencia de la señal también en el cliente (antes solo se hacía
        // en el servidor), para que ambos midan desde la señal de la ronda actual.
        LocalDrawSignalTime = 0f;

        foreach (var p in _activePlayers)
        {
            if (p != null)
            {
                // Método local: este RPC ya se ejecuta en todos los dispositivos (incluido el host),
                // así que no se anida otro RPC dentro.
                p.ResetPlayerStateLocal();
                p.ResetMuzzleFlash();
            }
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void FreezeAllPlayersCompletelyClientRpc()
    {
        foreach (var p in _activePlayers)
        {
            if (p != null)
            {
                p.enabled = false;
            }
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowRestartUIButtonClientRpc()
    {
        if (restartButtonUI != null)
        {
            restartButtonUI.SetActive(true);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void HideRestartUIButtonClientRpc()
    {
        if (restartButtonUI != null)
        {
            restartButtonUI.SetActive(false);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ResetAllScreens();
            UIManager.Instance.UpdateScoreUI(0, 0);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void HideGameplayElementsClientRpc()
    {
        if (UIManager.Instance != null && UIManager.Instance.statusText != null)
        {
            UIManager.Instance.statusText.text = "";
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void TriggerAnimationAllClientsClientRpc(string triggerName)
    {
        if (currentGameState.Value == GameState.GameEnded) return;

        foreach (var p in _activePlayers)
        {
            if (p != null)
            {
                p.PlayAnimation(triggerName);
            }
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void PlayTargetAnimationClientRpc(ulong targetClientId, string triggerName)
    {
        foreach (var p in _activePlayers)
        {
            if (p != null && p.OwnerClientId == targetClientId)
            {
                p.PlayAnimation(triggerName);
            }
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void PlayGunshotClientRpc(ulong shooterClientId)
    {
        foreach (var p in _activePlayers)
        {
            if (p != null && p.OwnerClientId == shooterClientId)
            {
                p.PlayRemoteShot();
            }
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void UpdateStatusTextClientRpc(string message)
    {
        if (currentGameState.Value == GameState.GameEnded) return;

        if (UIManager.Instance != null && UIManager.Instance.statusText != null)
        {
            UIManager.Instance.statusText.text = message;
            UIManager.Instance.statusText.color = Color.white;
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void PlayWesternMusicClientRpc()
    {
        MainMenuController.Instance?.PauseMenuMusic();

        if (managerAudio != null && westernMusicSFX != null)
        {
            managerAudio.clip = westernMusicSFX;
            managerAudio.loop = true;
            managerAudio.Play();
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void TriggerDrawClientRpc(double targetDrawServerTime)
    {
        if (currentGameState.Value == GameState.GameEnded) return;

        StartCoroutine(ExecuteDrawSignalRoutine(targetDrawServerTime));
    }

    private IEnumerator ExecuteDrawSignalRoutine(double targetDrawServerTime)
    {
        if (NetworkManager.Singleton != null)
        {
            double remaining = targetDrawServerTime - NetworkManager.Singleton.ServerTime.Time;
            if (remaining > 0.005)
            { 
                yield return new WaitForSeconds((float)remaining);
            }
        }

        if (currentGameState.Value == GameState.GameEnded) yield break;

        // Registramos el milisegundo exacto en que la pantalla de este cliente muestra la señal y suena la campana
        LocalDrawSignalTime = Time.realtimeSinceStartupAsDouble;

        // Detenemos la música de forma local (sin ClientRpc para no generar excepciones en clientes)
        StopLocalMusic();

        if (managerAudio != null && readyToShootSFX != null)
        {
            managerAudio.PlayOneShot(readyToShootSFX, 0.8f);
        }

        if (UIManager.Instance != null) 
        {
            UIManager.Instance.ShowDrawSignal();
        }
    }   

    /// <summary>
    /// Calcula el tiempo de reacción humano exacto transcurrido desde que este dispositivo recibió y mostró la señal.
    /// Inmune a la latencia de red.
    /// </summary>
    public float GetLocalReactionTime()
    {
        if (LocalDrawSignalTime > 0)
        {
            float elapsed = (float)(Time.realtimeSinceStartupAsDouble - LocalDrawSignalTime);
            return Mathf.Max(0.001f, elapsed);
        }
        return 0f;
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void AnnounceRoundWinnerClientRpc(ulong winnerId, int hScore, int cScore, float reactionTime = 0f)
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.UpdateScoreUI(hScore, cScore);

            bool isLocal = NetworkManager.Singleton.LocalClientId == winnerId;
            string timeStr = reactionTime > 0 ? $" \n(Tiempo: {reactionTime:F3}s)" : "";

            UIManager.Instance.statusText.text = isLocal ? $"¡GANASTE LA RONDA!{timeStr}" : $"¡PERDISTE LA RONDA!{timeStr}";
            UIManager.Instance.statusText.color = isLocal ? Color.green : Color.red;
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void AnnounceFoulClientRpc(ulong offenderId, ulong winnerId, int hScore, int cScore)
    {
        if (managerAudio != null && foulSFX != null)
        {
            if (foulSoundDelay > 0f)
            {
                StartCoroutine(PlayDelayedFoulSoundRoutine(foulSoundDelay));
            }
            else
            {
                managerAudio.PlayOneShot(foulSFX, foulSoundVolume);
            }
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.UpdateScoreUI(hScore, cScore);

            bool isLocalOffender = NetworkManager.Singleton.LocalClientId == offenderId;
            UIManager.Instance.statusText.text = isLocalOffender ? "¡DISPARASTE ANTES DE TIEMPO! (FALTA)" : "¡EL RIVAL SE ADELANTÓ!";
            UIManager.Instance.statusText.color = isLocalOffender ? Color.red : Color.green;
        }
    }

    private IEnumerator PlayDelayedFoulSoundRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (currentGameState.Value == GameState.Lobby) yield break;

        if (managerAudio != null && foulSFX != null)
        {
            managerAudio.PlayOneShot(foulSFX, foulSoundVolume);
        }
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void AnnounceMatchWinnerClientRpc(ulong matchWinnerId, float hostBestTime, float clientBestTime)
    {
        if (UIManager.Instance != null)
        {
            bool isHostLocal = NetworkManager.Singleton.IsServer;
            float myBestTime = isHostLocal ? hostBestTime : clientBestTime;

            string myTimeStr = myBestTime > 0 ? $"Tu mejor tiempo: {myBestTime:F3}s" : "Tu mejor tiempo: N/A";

            UIManager.Instance.ShowWinner(matchWinnerId, myTimeStr);
        }
    }

    // Método público para atender la solicitud de volver al menú desde la UI
    public void RequestReturnToMainMenu()
    {
        if (IsServer)
        {
            ReturnToMainMenuForAll();
        }
        else
        {
            RequestReturnToMainMenuServerRpc();
        }
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestReturnToMainMenuServerRpc()
    {
        ReturnToMainMenuForAll();
    }
}