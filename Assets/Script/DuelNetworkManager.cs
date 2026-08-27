using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class DuelNetworkManager : NetworkBehaviour
{
    public static DuelNetworkManager Instance;

    public NetworkVariable<GameState> currentGameState = new NetworkVariable<GameState>(GameState.Lobby);
    public NetworkVariable<int> hostScore = new NetworkVariable<int>(0);
    public NetworkVariable<int> clientScore = new NetworkVariable<int>(0);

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

    private void Awake()
    {
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        if (IsServer && NetworkManager.Singleton.ConnectedClients.Count == 2)
        {
            hostScore.Value = 0;
            clientScore.Value = 0;
            StartCoroutine(StartDuelSequence());
        }
    }

    public IEnumerator StartDuelSequence()
    {
        int currentRound = hostScore.Value + clientScore.Value + 1;

        // Paso 1: Cara a Cara
        currentGameState.Value = GameState.FaceToFace;
        UpdateStatusTextClientRpc($"RONDA {currentRound} - ¡CARA A CARA!");
        TriggerAnimationAllClientsClientRpc("Start_FaceToFace");
        yield return new WaitForSeconds(2.5f);

        // Paso 2: El texto da la orden -> Se dan la vuelta a Espalda con Espalda
        currentGameState.Value = GameState.BackToBack;
        UpdateStatusTextClientRpc("¡ESPALDA CON ESPALDA!");
        TriggerAnimationAllClientsClientRpc("Anim_BackToBack");
        yield return new WaitForSeconds(3f);

        // Paso 3: Alejándose
        currentGameState.Value = GameState.WalkingAway;
        UpdateStatusTextClientRpc("ALEJÁNDOSE... (¡NO DISPARES!)");
        TriggerAnimationAllClientsClientRpc("Anim_WalkingAway");
        yield return new WaitForSeconds(4f);

        // Paso 4: Señal para disparar
        float randomDelay = Random.Range(2f, 5f);
        yield return new WaitForSeconds(randomDelay);

        currentGameState.Value = GameState.ReadyToShoot;
        _drawTimestamp = NetworkManager.Singleton.ServerTime.Time;
        TriggerDrawClientRpc(_drawTimestamp);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void SubmitShotServerRpc(ulong playerId, double shotTimestamp)
    {
        // 1. Disparo a tiempo (Acierto)
        if (currentGameState.Value == GameState.ReadyToShoot)
        {
            currentGameState.Value = GameState.RoundEnded;
            ProcessRoundWinner(playerId, false);
        }
        // 2. Disparo antes de tiempo (Falta)
        else if (currentGameState.Value == GameState.WalkingAway || currentGameState.Value == GameState.BackToBack)
        {
            currentGameState.Value = GameState.RoundEnded;

            ulong winnerId;
            var connectedClients = NetworkManager.Singleton.ConnectedClientsIds;

            if (connectedClients.Count >= 2)
            {
                winnerId = (playerId == connectedClients[0]) ? connectedClients[1] : connectedClients[0];
            }
            else
            {
                winnerId = playerId;
            }

            ProcessRoundWinner(winnerId, true, playerId);
        }
    }

    private void ProcessRoundWinner(ulong winnerId, bool isFoul, ulong offenderId = 0)
    {
        ulong loserId = 0;
        var connectedClients = NetworkManager.Singleton.ConnectedClientsIds;

        if (connectedClients.Count >= 2)
        {
            loserId = (winnerId == connectedClients[0]) ? connectedClients[1] : connectedClients[0];
        }

        if (isFoul)
        {
            // SI HAY FALTA: El infractor se da la vuelta e indica descalificación / gesto de error
            AnnounceFoulClientRpc(offenderId, winnerId, hostScore.Value, clientScore.Value);
            PlayTargetAnimationClientRpc(offenderId, "Anim_Turn_Ready");
            PlayTargetAnimationClientRpc(offenderId, "Anim_Foul_Disqualified");
        }
        else
        {
            // SI DISPARÓ BIEN: Sumar punto
            if (winnerId == connectedClients[0]) hostScore.Value++;
            else clientScore.Value++;

            AnnounceRoundWinnerClientRpc(winnerId, hostScore.Value, clientScore.Value);

            // El ganador se da la vuelta y dispara
            PlayTargetAnimationClientRpc(winnerId, "Anim_Turn_Ready");
            PlayTargetAnimationClientRpc(winnerId, "Anim_FastDraw_Shoot");

            // El perdedor ejecuta animación de caída/derrota
            PlayTargetAnimationClientRpc(loserId, "Anim_GetShot_Death");
        }

        // Evaluar victoria o reiniciar ronda
        if (hostScore.Value >= 2 || clientScore.Value >= 2)
        {
            currentGameState.Value = GameState.GameEnded;
            StartCoroutine(EndGameSequence(winnerId));
        }
        else
        {
            StartCoroutine(NextRoundSequence());
        }
    }

    private IEnumerator NextRoundSequence()
    {
        yield return new WaitForSeconds(4f);
        StartCoroutine(StartDuelSequence());
    }

    private IEnumerator EndGameSequence(ulong matchWinnerId)
    {
        yield return new WaitForSeconds(3f);
        AnnounceMatchWinnerClientRpc(matchWinnerId);
    }

    // --- CLIENT RPCs ---

    [ClientRpc]
    private void TriggerAnimationAllClientsClientRpc(string triggerName)
    {
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsInactive.Exclude);
        foreach (var p in players)
        {
            p.PlayAnimation(triggerName);
        }
    }

    [ClientRpc]
    private void PlayTargetAnimationClientRpc(ulong targetClientId, string triggerName)
    {
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsInactive.Exclude);
        foreach (var p in players)
        {
            if (p.OwnerClientId == targetClientId)
            {
                p.PlayAnimation(triggerName);
            }
        }
    }

    [ClientRpc]
    private void UpdateStatusTextClientRpc(string message)
    {
        if (UIManager.Instance != null && UIManager.Instance.statusText != null)
        {
            UIManager.Instance.statusText.text = message;
            UIManager.Instance.statusText.color = Color.white;
        }
    }

    [ClientRpc]
    private void TriggerDrawClientRpc(double drawTime)
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowDrawSignal();
        }
    }

    [ClientRpc]
    private void AnnounceRoundWinnerClientRpc(ulong winnerId, int hScore, int cScore)
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.UpdateScoreUI(hScore, cScore);

            bool isLocal = NetworkManager.Singleton.LocalClientId == winnerId;
            UIManager.Instance.statusText.text = isLocal ? "¡GANASTE LA RONDA!" : "¡PERDISTE LA RONDA!";
            UIManager.Instance.statusText.color = isLocal ? Color.green : Color.red;
        }
    }

    [ClientRpc]
    private void AnnounceFoulClientRpc(ulong offenderId, ulong winnerId, int hScore, int cScore)
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.UpdateScoreUI(hScore, cScore);

            bool isLocalOffender = NetworkManager.Singleton.LocalClientId == offenderId;
            UIManager.Instance.statusText.text = isLocalOffender ? "¡DISPARASTE ANTES DE TIEMPO! (FALTA)" : "¡EL RIVAL SE ADELANTÓ!";
            UIManager.Instance.statusText.color = isLocalOffender ? Color.red : Color.green;
        }
    }

    [ClientRpc]
    private void AnnounceMatchWinnerClientRpc(ulong matchWinnerId)
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ShowWinner(matchWinnerId);
        }
    }
}