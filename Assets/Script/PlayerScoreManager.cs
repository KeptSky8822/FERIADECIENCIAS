using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerScoreManager : MonoBehaviour
{
    [Header("UI Victoria")]
    [SerializeField] private TMP_InputField winNameInputField;
    [SerializeField] private GameObject winSaveSuccessFeedback;
    [SerializeField] private Button winSaveButton;

    [Header("UI Derrota")]
    [SerializeField] private TMP_InputField loseNameInputField;
    [SerializeField] private GameObject loseSaveSuccessFeedback;
    [SerializeField] private Button loseSaveButton;

    [Header("Paneles de Navegación")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject winScreen;
    [SerializeField] private GameObject loseScreen;

    private float _currentBestTime;

    public void SetValue(float bestTime)
    {
        _currentBestTime = bestTime;
    }

    public void OnClick_SaveScoreWin()
    {
        SaveAndExit(winNameInputField, winSaveSuccessFeedback, winSaveButton);
    }

    public void OnClick_SaveScoreLose()
    {
        SaveAndExit(loseNameInputField, loseSaveSuccessFeedback, loseSaveButton);
    }

    private void SaveAndExit(TMP_InputField inputField, GameObject feedback, Button saveButton)
    {
        if (inputField == null) return;

        string playerName = inputField.text;

        if (string.IsNullOrWhiteSpace(playerName))
        {
            playerName = "Forastero Anónimo";
        }

        // --- GUARDADO EN JSON ---
        ScoreDataHandler.SaveScore(playerName, _currentBestTime);

        if (_currentBestTime > 0f)
        {
            Debug.Log($"¡Récord guardado! Vaquero: {playerName} - Tiempo: {_currentBestTime:F3}s");
        }
        else
        {
            Debug.Log($"¡Registro guardado como N/A! Vaquero: {playerName} (Sin tiempo válido / Falta)");
        }

        // Desactivamos la caja de texto y ocultamos el botón de guardar
        inputField.interactable = false;
        if (saveButton != null) saveButton.gameObject.SetActive(false);

        // Mostramos el mensaje de éxito
        if (feedback != null) feedback.SetActive(true);

        // Espera 1.5 segundos y ejecuta la transición al Menú Principal
        Invoke("ReturnToMainMenuPanel", 1.5f);
    }

    private void ReturnToMainMenuPanel()
    {
        ResetManager();

        if (winScreen != null) winScreen.SetActive(false);
        if (loseScreen != null) loseScreen.SetActive(false);

        if (UIManager.Instance != null)
        {
            UIManager.Instance.ReturnToMainMenuLocal();
            return;
        }

        // Fallback en caso de que UIManager no esté en la escena
        if (Unity.Netcode.NetworkManager.Singleton != null && (Unity.Netcode.NetworkManager.Singleton.IsConnectedClient || Unity.Netcode.NetworkManager.Singleton.IsListening))
        {
            Unity.Netcode.NetworkManager.Singleton.Shutdown();
        }
    }

    // Método para limpiar por completo los inputs, botones, feedbacks y el tiempo
    public void ResetManager()
    {
        // Reiniciamos el tiempo a 0 para que no se arrastre a la siguiente partida
        _currentBestTime = 0f;

        if (winNameInputField != null)
        {
            winNameInputField.text = "";
            winNameInputField.interactable = true;
        }

        if (loseNameInputField != null)
        {
            loseNameInputField.text = "";
            loseNameInputField.interactable = true;
        }

        if (winSaveSuccessFeedback != null) winSaveSuccessFeedback.SetActive(false);
        if (loseSaveSuccessFeedback != null) loseSaveSuccessFeedback.SetActive(false);

        if (winSaveButton != null)
        {
            winSaveButton.gameObject.SetActive(true);
            winSaveButton.interactable = true;
        }

        if (loseSaveButton != null)
        {
            loseSaveButton.gameObject.SetActive(true);
            loseSaveButton.interactable = true;
        }
    }
}