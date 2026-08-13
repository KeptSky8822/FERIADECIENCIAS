using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.UI;

public class NetworkUI : MonoBehaviour
{
    public InputField ipInputField;

    // ✅ CAMBIADO: Se usa el nombre correcto de la clase (DuelNetworkManager)
    public DuelNetworkManager duelManager;

    public void HostGame()
    {
        NetworkManager.Singleton.StartHost();
    }

    public void JoinGame()
    {
        if (!string.IsNullOrEmpty(ipInputField.text))
        {
            NetworkManager.Singleton.GetComponent<UnityTransport>().ConnectionData.Address = ipInputField.text;
        }
        NetworkManager.Singleton.StartClient();
    }

    public void StartDuel()
    {
        if (NetworkManager.Singleton.IsServer)
        {
            // Opcional: Asegúrate de tener un método público en DuelNetworkManager que inicie la secuencia
            // p. ej. duelManager.StartCoroutine(duelManager.StartDuelSequence());
        }
    }
}