using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using TMPro;

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [Header("Referencias de Red")]
    public DuelNetworkManager duelManager;

    [Header("Lobby UI")]
    public GameObject lobbyPanel;

    [Header("Configuración de Red Manual (Cliente)")]
    [SerializeField] private string ipServidorFija = "127.0.0.1";
    [SerializeField] private ushort puertoServidor = 7777;

    [Header("Paneles del Menú")]
    public GameObject mainMenuPanel;
    public GameObject rankingPanel;

    [Header("Gameplay UI")]
    public TextMeshProUGUI statusText;
    public GameObject winScreen;
    public GameObject loseScreen;

    [Header("Nuevos Elementos de UI (Búsqueda / Cancelación)")]
    public GameObject marcoScoreText;
    public GameObject botonCancelarRiva; // Asigna el botón "cancelar rival" desde el Inspector

    [Header("Ranking / Tiempos UI")]
    [SerializeField] private TextMeshProUGUI rankingTextWin;
    [SerializeField] private TextMeshProUGUI rankingTextLose;

    [Header("Score UI")]
    public TextMeshProUGUI scoreText;

    [Header("Gestor de Guardado y Pantalla Final")]
    [SerializeField] private PlayerScoreManager playerScoreManager;
    [SerializeField] private TMP_InputField winNameInputField;
    [SerializeField] private TMP_InputField loseNameInputField;

    private float _lastExtractedTime = 0f;
    private bool _isQuittingLocally = false;

    public void SetQuittingLocally(bool isQuitting)
    {
        _isQuittingLocally = isQuitting;
    }

    private void Awake()
    {
        Instance = this;

        if (scoreText != null)
        {
            scoreText.text = "";
            scoreText.gameObject.SetActive(false);
        }

        // Aseguramos que inicien ocultos
        if (marcoScoreText != null) marcoScoreText.SetActive(false);
        if (botonCancelarRiva != null) botonCancelarRiva.SetActive(false);
    }

    private void OnEnable()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback += HandleClientDisconnect;
        }
    }

    private void OnDisable()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= HandleClientDisconnect;
        }
    }

    private void HandleClientDisconnect(ulong clientId)
    {
        // 1. Ante cualquier desconexión intempestiva (ej: Alt+F4 del rival), silenciamos de inmediato todos los sonidos del enfrentamiento
        if (duelManager != null)
        {
            duelManager.StopAllDuelAudio();
        }

        if (_isQuittingLocally) return;

        // Si ya estamos en el Menú Principal, ignorar cualquier desconexión residual de la red
        if (mainMenuPanel != null && mainMenuPanel.activeSelf)
        {
            return;
        }

        // Si este jugador está actualmente en la pantalla de victoria o derrota escribiendo su nombre,
        // NO lo interrumpimos: lo dejamos guardar su puntuación con tranquilidad.
        if ((winScreen != null && winScreen.activeSelf) || (loseScreen != null && loseScreen.activeSelf))
        {
            return;
        }

        if (duelManager != null && duelManager.currentGameState.Value == DuelNetworkManager.GameState.GameEnded)
        {
            return;
        }

        // Si el NetworkManager ya no está escuchando o está apagándose, no reactivar nada
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || NetworkManager.Singleton.ShutdownInProgress)
        {
            return;
        }

        if (!NetworkManager.Singleton.IsServer)
        {
            Debug.Log("Se perdió la conexión con el Host. Volviendo al menú principal...");
            ReturnToMainMenuLocal();
        }
        else if (NetworkManager.Singleton.IsServer)
        {
            if (clientId != NetworkManager.Singleton.LocalClientId)
            {
                Debug.Log($"El cliente {clientId} se ha desconectado.");

                // Solo reactivamos el panel de espera si estábamos efectivamente en el Lobby buscando rival
                // y el jugador NO está en el menú principal ni saliendo.
                if (duelManager != null && duelManager.currentGameState.Value == DuelNetworkManager.GameState.Lobby)
                {
                    if (lobbyPanel != null) lobbyPanel.SetActive(true);

                    if (statusText != null)
                    {
                        statusText.gameObject.SetActive(true);
                        statusText.text = "Esperando rival...";
                        statusText.color = Color.white;
                    }

                    // Si se desconecta el cliente, reactivamos el botón de cancelar para el Host
                    if (botonCancelarRiva != null) botonCancelarRiva.SetActive(true);

                    ResetAllScreens();
                }
                else
                {
                    // Si la partida ya estaba en curso o terminada, volvemos limpiamente al menú sin dejar el host abierto
                    ResetAllScreens();
                    ReturnToMainMenuLocal();
                }
            }
        }
    }

    public void ReturnToLobbyDueToHostDisconnect()
    {
        ReturnToMainMenuLocal();
    }

    public void ReturnToLobbyFromEndScreen()
    {
        VolverAlMenuPrincipalSeguro();
    }

    // --- ACCIÓN PARA EL BOTÓN BóTON_CANCELAR_RIVA ---
    public void OnClick_CancelarBusquedaRival()
    {
        _isQuittingLocally = true;
        MainMenuController.Instance?.PauseMenuMusic();

        if (duelManager != null)
        {
            duelManager.StopAllDuelAudio();
        }

        StartCoroutine(ReturnToLobbyRoutine());
    }

    private IEnumerator ReturnToLobbyRoutine()
    {
        MainMenuController.Instance?.PauseMenuMusic();

        if (duelManager != null)
        {
            duelManager.StopAllDuelAudio();
        }

        if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsConnectedClient || NetworkManager.Singleton.IsListening))
        {
            NetworkManager.Singleton.Shutdown();

            while (NetworkManager.Singleton != null && NetworkManager.Singleton.ShutdownInProgress)
            {
                yield return null;
            }
        }

        if (duelManager != null)
        {
            duelManager.ForceResetToLobbyState();
        }

        if (lobbyPanel != null)
        {
            lobbyPanel.SetActive(true);
        }

        if (statusText != null)
        {
            statusText.text = "";
            statusText.gameObject.SetActive(false);
        }

        if (scoreText != null)
        {
            scoreText.text = "";
            scoreText.gameObject.SetActive(false);
        }

        ResetAllScreens();
        _isQuittingLocally = false;
    }

    public void StartHost()
    {
        StartCoroutine(StartHostRoutine());
    }

    private IEnumerator StartHostRoutine()
    {
        _isQuittingLocally = false;
        MainMenuController.Instance?.PauseMenuMusic();

        if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsConnectedClient || NetworkManager.Singleton.ShutdownInProgress))
        {
            NetworkManager.Singleton.Shutdown();
            while (NetworkManager.Singleton != null && NetworkManager.Singleton.ShutdownInProgress)
            {
                yield return null;
            }
        }

        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (transport != null)
        {
            transport.SetConnectionData("0.0.0.0", puertoServidor);
        }

        NetworkManager.Singleton.StartHost();

        if (lobbyPanel != null) lobbyPanel.SetActive(false);

        if (statusText != null)
        {
            statusText.gameObject.SetActive(true);
            statusText.text = "Buscando rival...";
            statusText.color = Color.white;
        }

        if (scoreText != null)
        {
            scoreText.gameObject.SetActive(true);
            scoreText.text = "0 - 0";
        }

        // Activamos la imagen de marco de score y el botón cancelar mientras busca
        if (marcoScoreText != null) marcoScoreText.SetActive(true);
        if (botonCancelarRiva != null) botonCancelarRiva.SetActive(true);
    }

    public void StartClient()
    {
        StartCoroutine(StartClientRoutine());
    }

    private IEnumerator StartClientRoutine()
    {
        _isQuittingLocally = false;
        MainMenuController.Instance?.PauseMenuMusic();

        if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.IsConnectedClient || NetworkManager.Singleton.ShutdownInProgress))
        {
            NetworkManager.Singleton.Shutdown();
            while (NetworkManager.Singleton != null && NetworkManager.Singleton.ShutdownInProgress)
            {
                yield return null;
            }
        }

        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (transport != null)
        {
            string ipAddress = ipServidorFija;
            string rutaConfig = Path.Combine(Application.dataPath, "../config.txt");

            try
            {
                if (File.Exists(rutaConfig))
                {
                    string ipLeida = File.ReadAllText(rutaConfig).Trim();
                    if (!string.IsNullOrEmpty(ipLeida))
                    {
                        ipAddress = ipLeida;
                    }
                }
                else
                {
                    File.WriteAllText(rutaConfig, ipServidorFija);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("No se pudo leer config.txt: " + e.Message);
            }

            transport.SetConnectionData(ipAddress, puertoServidor);
        }

        NetworkManager.Singleton.StartClient();

        if (lobbyPanel != null) lobbyPanel.SetActive(false);

        if (statusText != null)
        {
            statusText.gameObject.SetActive(true);
            statusText.text = "Conectando al duelo...";
            statusText.color = Color.white;
        }

        if (scoreText != null)
        {
            scoreText.gameObject.SetActive(true);
            scoreText.text = "0 - 0";
        }

        // Activamos la imagen del marco y el botón de cancelar para el cliente
        if (marcoScoreText != null) marcoScoreText.SetActive(true);
        if (botonCancelarRiva != null) botonCancelarRiva.SetActive(true);
    }

    public void StartDuel()
    {
        // Al iniciar activamente el duelo, ocultamos el botón de cancelar
        if (botonCancelarRiva != null) botonCancelarRiva.SetActive(false);

        if (NetworkManager.Singleton.IsServer && duelManager != null)
        {
            duelManager.StartCoroutine(duelManager.StartDuelSequence());
        }
    }

    public void ShowDrawSignal()
    {
        if (statusText != null)
        {
            statusText.gameObject.SetActive(true);
            statusText.text = "¡DISPARAN!";
            statusText.color = Color.red;
        }
    }

    public void ShowWinner(ulong winnerId, string rankingDetails = "")
    {
        bool isLocalWinner = (NetworkManager.Singleton.LocalClientId == winnerId);

        if (lobbyPanel != null) lobbyPanel.SetActive(false);

        // Ocultamos el botón de cancelar durante la pantalla de resultados
        if (botonCancelarRiva != null) botonCancelarRiva.SetActive(false);

        _lastExtractedTime = ExtractTimeFromString(rankingDetails);

        // Aseguramos que los inputs y botones de guardar se limpien y reactiven para el jugador
        if (playerScoreManager != null)
        {
            playerScoreManager.ResetManager();
            playerScoreManager.SetValue(_lastExtractedTime);
        }

        if (isLocalWinner)
        {
            if (winScreen != null)
            {
                winScreen.SetActive(true);
                if (rankingTextWin != null) rankingTextWin.text = rankingDetails;
            }
        }
        else
        {
            if (loseScreen != null)
            {
                loseScreen.SetActive(true);
                if (rankingTextLose != null) rankingTextLose.text = rankingDetails;
            }
        }
    }

    public void OnClick_SaveAndReturnWin()
    {
        string playerName = "Vaquero Anónimo";
        if (winNameInputField != null && !string.IsNullOrEmpty(winNameInputField.text))
        {
            playerName = winNameInputField.text.Trim();
        }

        ScoreDataHandler.SaveScore(playerName, _lastExtractedTime);
        VolverAlMenuPrincipalSeguro();
    }

    public void OnClick_SaveAndReturnLose()
    {
        string playerName = "Vaquero Anónimo";
        if (loseNameInputField != null && !string.IsNullOrEmpty(loseNameInputField.text))
        {
            playerName = loseNameInputField.text.Trim();
        }

        ScoreDataHandler.SaveScore(playerName, 0f);
        VolverAlMenuPrincipalSeguro();
    }

    public void ReturnToMainMenuLocal()
    {
        _isQuittingLocally = true;

        if (duelManager != null)
        {
            duelManager.StopAllDuelAudio();
            duelManager.ForceResetToLobbyState();
        }

        if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsConnectedClient || NetworkManager.Singleton.IsListening))
        {
            NetworkManager.Singleton.Shutdown();
        }

        ResetAllScreens();

        if (lobbyPanel != null) lobbyPanel.SetActive(false);
        if (botonCancelarRiva != null) botonCancelarRiva.SetActive(false);
        if (marcoScoreText != null) marcoScoreText.SetActive(false);

        if (statusText != null)
        {
            statusText.text = "";
            statusText.gameObject.SetActive(false);
        }

        if (scoreText != null)
        {
            scoreText.text = "";
            scoreText.gameObject.SetActive(false);
        }

        if (mainMenuPanel != null)
        {
            mainMenuPanel.SetActive(true);
        }

        MainMenuController mainMenu = FindAnyObjectByType<MainMenuController>();
        if (mainMenu != null)
        {
            mainMenu.ShowMainMenu();
        }

        // Dejamos _isQuittingLocally = true mientras el jugador esté en el menú principal
        // para que ningún callback de desconexión residual de Netcode reabra el panel de lobby.
    }

    private void VolverAlMenuPrincipalSeguro()
    {
        ReturnToMainMenuLocal();
    }

    private float ExtractTimeFromString(string details)
    {
        try
        {
            if (string.IsNullOrEmpty(details)) return 0f;

            System.Text.RegularExpressions.MatchCollection matches = System.Text.RegularExpressions.Regex.Matches(details, @"\d+[.,]\d+");

            if (matches.Count > 0)
            {
                string numStr = matches[matches.Count - 1].Value.Replace(',', '.');

                if (float.TryParse(numStr, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float parsedTime))
                {
                    return parsedTime;
                }
            }

            System.Text.RegularExpressions.Match singleMatch = System.Text.RegularExpressions.Regex.Match(details, @"\d+");
            if (singleMatch.Success)
            {
                if (float.TryParse(singleMatch.Value, out float parsedInt))
                {
                    if (parsedInt > 0f) return parsedInt;
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning(e.Message);
        }

        return 0f;
    }

    public void ShowFoul(ulong offenderId, ulong winnerId, string rankingDetails = "")
    {
        bool isLocalOffender = (NetworkManager.Singleton.LocalClientId == offenderId);
        if (statusText != null)
        {
            statusText.gameObject.SetActive(true);
            statusText.text = isLocalOffender ? "¡DISPARO ANTES DE TIEMPO! (DESCALIFICADO)" : "¡EL RIVAL COMETIÓ FALTA!";
        }
        ShowWinner(winnerId, rankingDetails);
    }

    public void UpdateScoreUI(int hostScore, int clientScore)
    {
        if (scoreText != null)
        {
            scoreText.gameObject.SetActive(true);
            scoreText.text = $"{hostScore} - {clientScore}";
        }
    }

    public void OpenRankingPanel()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (rankingPanel != null) rankingPanel.SetActive(true);
    }

    public void CloseRankingPanel()
    {
        if (rankingPanel != null) rankingPanel.SetActive(false);

        // Volvemos por el mismo camino que el resto de las salidas al menú
        // para que la música se reanude y los paneles queden consistentes.
        MainMenuController mainMenu = FindAnyObjectByType<MainMenuController>();
        if (mainMenu != null)
        {
            mainMenu.ShowMainMenu();
        }
        else if (mainMenuPanel != null)
        {
            mainMenuPanel.SetActive(true);
        }
    }

    public void ResetAllScreens()
    {
        if (winScreen != null) winScreen.SetActive(false);
        if (loseScreen != null) loseScreen.SetActive(false);

        if (rankingTextWin != null) rankingTextWin.text = "";
        if (rankingTextLose != null) rankingTextLose.text = "";

        if (marcoScoreText != null) marcoScoreText.SetActive(false);
        if (botonCancelarRiva != null) botonCancelarRiva.SetActive(false);

        if (statusText != null)
        {
            statusText.gameObject.SetActive(true);
            statusText.text = "";
        }

        if (scoreText != null)
        {
            scoreText.text = "";
            scoreText.gameObject.SetActive(false);
        }

        if (playerScoreManager != null)
        {
            playerScoreManager.ResetManager();
        }
    }
}