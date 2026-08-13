using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using TMPro; // Importante para TextMeshPro

public class UIManager : MonoBehaviour
{
    public static UIManager Instance;

    [Header("Referencias de Red")]
    public DuelNetworkManager duelManager;

    [Header("Lobby UI")]
    public GameObject lobbyPanel;
    public TMP_InputField ipInputField; // Compatible con TextMeshPro

    [Header("Gameplay UI")]
    public TextMeshProUGUI statusText; // Compatible con TextMeshPro
    public GameObject winScreen;
    public GameObject loseScreen;

    private void Awake()
    {
        Instance = this;
    }

    public void StartHost()
    {
        NetworkManager.Singleton.StartHost();
        if (lobbyPanel != null) lobbyPanel.SetActive(false);
    }

    public void StartClient()
    {
        var transport = NetworkManager.Singleton.GetComponent<UnityTransport>();
        if (!string.IsNullOrEmpty(ipInputField.text))
        {
            transport.ConnectionData.Address = ipInputField.text;
        }
        NetworkManager.Singleton.StartClient();
        if (lobbyPanel != null) lobbyPanel.SetActive(false);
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
}