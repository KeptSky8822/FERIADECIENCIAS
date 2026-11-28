using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

public class MainMenuController : MonoBehaviour
{
    public static MainMenuController Instance { get; private set; }

    [Header("Paneles de la UI")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject howToPlayModal;
    [SerializeField] private GameObject optionsPanel;
    [SerializeField] private GameObject creditsPanel;

    [Header("Botones Opcionales")]
    [SerializeField] private Button creditsButton;

    [Header("Audio de Fondo")]
    [SerializeField] private AudioSource backgroundMusicSource;
    [SerializeField] private AudioClip menuMusicClip;

    [Header("Efectos de Audio UI")]
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip buttonClickSFX; // Arrastrá aquí tu clip de clic para los botones
    [Range(0f, 1f)]
    [SerializeField] private float buttonSoundVolume = 1f;

    [Header("Estilo de Botones (Oeste)")]
    [Tooltip("Aplica colores temáticos del oeste al pasar el mouse o seleccionar el botón.")]
    [SerializeField] private bool applyWesternColors = true;
    [Tooltip("Si está activo, aplica los colores solo a los botones del Menú Principal. Si está desmarcado, se aplica a todos los menús del juego.")]
    [SerializeField] private bool onlyMainMenuButtons = false;
    [SerializeField] private Color buttonHighlightColor = new Color(0.92f, 0.67f, 0.18f, 1f); // Dorado / Ámbar Oeste
    [SerializeField] private Color buttonSelectedColor = new Color(0.85f, 0.58f, 0.12f, 1f);  // Dorado Selección
    [SerializeField] private Color buttonPressedColor = new Color(0.47f, 0.21f, 0.06f, 1f);   // Cuero Rústico

    public AudioSource BackgroundMusicSource => backgroundMusicSource;

    private readonly HashSet<Button> _registeredButtons = new HashSet<Button>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Mantenemos referencia sin duplicar
        }
        else
        {
            Instance = this;
        }

        // 1. Cargar y aplicar el volumen general guardado a TODO el juego
        float savedMaster = PlayerPrefs.GetFloat("MasterVolume", 1f);
        AudioListener.volume = Mathf.Clamp01(savedMaster);

        // 2. Guardamos el clip original para poder restaurarlo si el AudioSource se queda sin él.
        if (menuMusicClip == null && backgroundMusicSource != null)
        {
            menuMusicClip = backgroundMusicSource.clip;
        }

        if (backgroundMusicSource != null)
        {
            backgroundMusicSource.playOnAwake = false;
        }

        InitUIAudioSource();
    }

    private void Start()
    {
        InitCreditsReferences();
        ShowMainMenu();
        RegisterAllButtons();
    }

    private void InitCreditsReferences()
    {
        // 1. Si no se asignó en el Inspector, buscar panel de créditos por nombre común
        if (creditsPanel == null)
        {
            Transform parentCanvas = mainMenuPanel != null ? mainMenuPanel.transform.parent : transform.parent;
            if (parentCanvas != null)
            {
                Transform found = parentCanvas.Find("CreditsPanel")
                               ?? parentCanvas.Find("CreditosPanel")
                               ?? parentCanvas.Find("CreditsModal")
                               ?? parentCanvas.Find("CreditosModal")
                               ?? parentCanvas.Find("Credits")
                               ?? parentCanvas.Find("Creditos");
                if (found != null)
                {
                    creditsPanel = found.gameObject;
                }
            }
        }

        // 2. Si no se asignó el botón de créditos, buscarlo dentro de mainMenuPanel
        if (creditsButton == null && mainMenuPanel != null)
        {
            Button[] buttons = mainMenuPanel.GetComponentsInChildren<Button>(true);
            foreach (Button btn in buttons)
            {
                if (btn.name.Equals("Btn_Credits", System.StringComparison.OrdinalIgnoreCase) ||
                    btn.name.Equals("Btn_Creditos", System.StringComparison.OrdinalIgnoreCase) ||
                    btn.name.Equals("Btn_Credito", System.StringComparison.OrdinalIgnoreCase))
                {
                    creditsButton = btn;
                    break;
                }
            }
        }

        if (creditsButton != null)
        {
            creditsButton.onClick.RemoveListener(OpenCredits);
            creditsButton.onClick.AddListener(OpenCredits);
        }
    }

    private void Update()
    {
        // Salvaguarda continua: Si salimos del menú principal (estamos en el lobby, buscando o jugando),
        // la música del menú NUNCA debe sonar.
        bool isLobbyActive = (UIManager.Instance != null && UIManager.Instance.lobbyPanel != null && UIManager.Instance.lobbyPanel.activeInHierarchy);
        bool isInMainMenu = (mainMenuPanel != null && mainMenuPanel.activeInHierarchy);

        if ((!isInMainMenu || isLobbyActive) && backgroundMusicSource != null && backgroundMusicSource.isPlaying)
        {
            backgroundMusicSource.Pause();
        }
    }

    public void ShowMainMenu()
    {
        if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
        if (howToPlayModal != null) howToPlayModal.SetActive(false);
        if (optionsPanel != null) optionsPanel.SetActive(false);
        if (creditsPanel != null) creditsPanel.SetActive(false);

        // Ocultar el lobby del UIManager al iniciar
        if (UIManager.Instance != null && UIManager.Instance.lobbyPanel != null)
        {
            UIManager.Instance.lobbyPanel.SetActive(false);
        }

        EnsureAudioListener();
        PlayMenuMusic();
        RegisterAllButtons();
    }

    private void InitUIAudioSource()
    {
        if (uiAudioSource == null)
        {
            AudioSource[] sources = GetComponents<AudioSource>();
            foreach (AudioSource src in sources)
            {
                if (src != backgroundMusicSource)
                {
                    uiAudioSource = src;
                    break;
                }
            }

            if (uiAudioSource == null)
            {
                uiAudioSource = gameObject.AddComponent<AudioSource>();
            }
        }

        if (uiAudioSource != null)
        {
            uiAudioSource.playOnAwake = false;
            uiAudioSource.spatialBlend = 0f; // 2D para UI
            uiAudioSource.ignoreListenerPause = true;
        }
    }

    public void RegisterAllButtons()
    {
        Button[] allButtons = FindObjectsByType<Button>(FindObjectsInactive.Include);
        foreach (Button btn in allButtons)
        {
            if (btn == null) continue;

            if (!_registeredButtons.Contains(btn))
            {
                btn.onClick.AddListener(PlayButtonSound);
                _registeredButtons.Add(btn);
            }

            if (applyWesternColors)
            {
                if (!onlyMainMenuButtons || (mainMenuPanel != null && btn.transform.IsChildOf(mainMenuPanel.transform)))
                {
                    ApplyWesternColors(btn);
                }
            }
        }
    }

    private void ApplyWesternColors(Button btn)
    {
        if (btn == null) return;

        if (btn.transition == Selectable.Transition.None)
        {
            btn.transition = Selectable.Transition.ColorTint;
        }

        if (btn.transition == Selectable.Transition.ColorTint)
        {
            ColorBlock colors = btn.colors;
            colors.highlightedColor = buttonHighlightColor;
            colors.selectedColor = buttonSelectedColor;
            colors.pressedColor = buttonPressedColor;
            btn.colors = colors;
        }
    }

    public void PlayButtonSound()
    {
        if (buttonClickSFX == null) return;

        if (uiAudioSource != null && uiAudioSource.gameObject.activeInHierarchy)
        {
            uiAudioSource.PlayOneShot(buttonClickSFX, buttonSoundVolume);
        }
        else
        {
            AudioSource.PlayClipAtPoint(buttonClickSFX, Camera.main != null ? Camera.main.transform.position : Vector3.zero, buttonSoundVolume);
        }
    }

    /// <summary>
    /// Reproduce o reanuda la música del menú solo si estamos efectivamente en el menú principal.
    /// </summary>
    public void PlayMenuMusic()
    {
        // Solo reproducir si estamos en el menú principal y el lobby NO está activo
        bool isLobbyActive = (UIManager.Instance != null && UIManager.Instance.lobbyPanel != null && UIManager.Instance.lobbyPanel.activeInHierarchy);
        bool isInMainMenu = (mainMenuPanel != null && mainMenuPanel.activeInHierarchy);

        if (!isInMainMenu || isLobbyActive)
        {
            return;
        }

        if (backgroundMusicSource == null)
        {
            Debug.LogWarning("[MainMenuController] No hay AudioSource asignado para la música del menú.");
            return;
        }

        if (backgroundMusicSource.clip == null && menuMusicClip != null)
        {
            backgroundMusicSource.clip = menuMusicClip;
        }

        if (backgroundMusicSource.clip == null)
        {
            Debug.LogWarning("[MainMenuController] La música del menú no tiene ningún AudioClip asignado.");
            return;
        }

        backgroundMusicSource.loop = true;

        // Respetar el estado guardado del Toggle de Música
        bool isMusicEnabled = PlayerPrefs.GetInt("MusicToggleState", 1) == 1;
        backgroundMusicSource.mute = !isMusicEnabled;

        if (!backgroundMusicSource.isPlaying)
        {
            backgroundMusicSource.Play();
        }
    }

    public void PauseMenuMusic()
    {
        if (backgroundMusicSource != null && backgroundMusicSource.isPlaying)
        {
            backgroundMusicSource.Pause();
        }
    }

    public void StopMenuMusic()
    {
        if (backgroundMusicSource != null)
        {
            backgroundMusicSource.Stop();
        }
    }

    /// <summary>
    /// Se asegura de que quede al menos un AudioListener activo al volver al menú.
    /// </summary>
    private void EnsureAudioListener()
    {
        AudioListener[] listeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);

        foreach (AudioListener listener in listeners)
        {
            if (listener != null && listener.enabled) return;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera == null) return;

        AudioListener mainListener = mainCamera.GetComponent<AudioListener>();
        if (mainListener == null)
        {
            mainListener = mainCamera.GetComponentInChildren<AudioListener>(true);
        }

        if (mainListener != null)
        {
            mainListener.enabled = true;
            Debug.LogWarning("[MainMenuController] No había AudioListener activo; se reactivó el de la cámara principal.");
        }
    }

    public void OnPlayButtonClicked()
    {
        // Detener música de inmediato al pasar al lobby
        PauseMenuMusic();

        if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
        if (UIManager.Instance != null && UIManager.Instance.lobbyPanel != null)
        {
            UIManager.Instance.lobbyPanel.SetActive(true);
        }
    }

    public void OpenHowToPlay()
    {
        if (howToPlayModal != null) howToPlayModal.SetActive(true);
        RegisterAllButtons();
    }

    public void CloseHowToPlay()
    {
        if (howToPlayModal != null) howToPlayModal.SetActive(false);
    }

    // --- NUEVOS MÉTODOS PARA OPCIONES ---
    public void OpenOptions()
    {
        if (optionsPanel != null) optionsPanel.SetActive(true);
        RegisterAllButtons();
    }

    public void CloseOptions()
    {
        if (optionsPanel != null) optionsPanel.SetActive(false);
    }

    // --- MÉTODOS PARA CRÉDITOS ---
    public void OpenCredits()
    {
        if (creditsPanel != null) creditsPanel.SetActive(true);
        RegisterAllButtons();
    }

    public void CloseCredits()
    {
        if (creditsPanel != null) creditsPanel.SetActive(false);
    }

    public void ExitGame()
    {
        Debug.Log("Intentando cerrar el juego desde el código...");
#if UNITY_EDITOR
        Debug.Log("Cerrando modo Play en Unity Editor...");
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}