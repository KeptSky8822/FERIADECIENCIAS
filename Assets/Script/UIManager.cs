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
    public TMP_InputField ipInputField;

    [Header("Gameplay UI")]
    public TextMeshProUGUI statusText;
    public GameObject winScreen;
    public GameObject loseScreen;

    [Header("Score UI")]
    public TextMeshProUGUI scoreText; // Asigna este componente desde el Inspector

    private void Awake()
    {
        Instance = this;

        // Limpiar cualquier texto residual en el marcador al arrancar el juego
        if (scoreText != null)
        {
            scoreText.text = "";
        }
    }

    public void StartHost()
    {
        NetworkManager.Singleton.StartHost();
        if (lobbyPanel != null) lobbyPanel.SetActive(false);

        // Asignar el texto de búsqueda al Host e inicializar marcador
        if (statusText != null)
        {
            statusText.text = "Buscando rival...";
            statusText.color = Color.white;
        }

        if (scoreText != null)
        {
            scoreText.text = "0 - 0";
        }
    }

    public void StartClient()
    {
        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();

        // Si el campo de texto está vacío, usa la IP local por defecto (127.0.0.1)
        string targetIP = string.IsNullOrEmpty(ipInputField.text) ? "127.0.0.1" : ipInputField.text;
        transport.ConnectionData.Address = targetIP;

        NetworkManager.Singleton.StartClient();
        if (lobbyPanel != null) lobbyPanel.SetActive(false);

        // Asignar el texto de conexión al Cliente e inicializar marcador
        if (statusText != null)
        {
            statusText.text = "Conectando al duelo...";
            statusText.color = Color.white;
        }

        if (scoreText != null)
        {
            scoreText.text = "0 - 0";
        }
    }

    public void StartDuel()
    {
        if (NetworkManager.Singleton.IsServer && duelManager != null)
        {
            duelManager.StartCoroutine(duelManager.StartDuelSequence());
        }
    }

    public void ShowDrawSignal()
    {
        if (statusText != null)
        {
            statusText.text = "¡DISPARAN!";
            statusText.color = Color.red;
        }
    }

    public void ShowWinner(ulong winnerId)
    {
        bool isLocalWinner = (NetworkManager.Singleton.LocalClientId == winnerId);
        if (isLocalWinner)
        {
            if (winScreen != null) winScreen.SetActive(true);
        }
        else
        {
            if (loseScreen != null) loseScreen.SetActive(true);
        }
    }

    public void ShowFoul(ulong offenderId, ulong winnerId)
    {
        bool isLocalOffender = (NetworkManager.Singleton.LocalClientId == offenderId);
        if (statusText != null)
        {
            statusText.text = isLocalOffender ? "¡DISPARO ANTES DE TIEMPO! (DESCALIFICADO)" : "¡EL RIVAL COMETIÓ FALTA!";
        }
        ShowWinner(winnerId);
    }

    public void UpdateScoreUI(int hostScore, int clientScore)
    {
        if (scoreText != null)
        {
            scoreText.text = $"{hostScore} - {clientScore}";
        }
    }
}