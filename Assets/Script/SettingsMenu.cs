using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Audio;
using TMPro;
using System.Collections.Generic;

public class SettingsMenu : MonoBehaviour
{
    [Header("Audio (AudioMixer)")]
    [SerializeField] private AudioMixer audioMixer;
    [SerializeField] private Slider masterVolumeSlider;
    [SerializeField] private Toggle musicToggle;

    [Header("Resolución")]
    [SerializeField] private TMP_Dropdown resolutionDropdown;

    // Lista fija de resoluciones comunes. Agregá o quitá las que quieras.
    private readonly (int width, int height)[] commonResolutions = new (int, int)[]
    {
        (1280, 720),
        (1366, 768),
        (1600, 900),
        (1680, 1050),
        (1920, 1080),
        (2560, 1440),
        (3840, 2160)
    };

    private List<Resolution> filteredResolutions;
    private int currentResolutionIndex = 0;

    private void Awake()
    {
        // Aplicamos el volumen general y el estado de la música guardados inmediatamente
        float savedMaster = PlayerPrefs.GetFloat("MasterVolume", 1f);
        ApplyMasterVolume(savedMaster);

        int savedMusicToggle = PlayerPrefs.GetInt("MusicToggleState", 1);
        ApplyMusicToggle(savedMusicToggle == 1);
    }

    void Start()
    {
        // 1. Configuración de Resoluciones (usando lista fija en vez de Screen.resolutions)
        filteredResolutions = new List<Resolution>();

        if (resolutionDropdown != null)
            resolutionDropdown.ClearOptions();

        List<string> options = new List<string>();
        int currentWidth = Screen.width;
        int currentHeight = Screen.height;

        for (int i = 0; i < commonResolutions.Length; i++)
        {
            Resolution res = new Resolution
            {
                width = commonResolutions[i].width,
                height = commonResolutions[i].height,
                refreshRateRatio = Screen.currentResolution.refreshRateRatio
            };

            filteredResolutions.Add(res);
            options.Add(res.width + " x " + res.height);

            if (res.width == currentWidth && res.height == currentHeight)
            {
                currentResolutionIndex = filteredResolutions.Count - 1;
            }
        }

        if (resolutionDropdown != null)
        {
            resolutionDropdown.AddOptions(options);

            // Cargar resolución guardada si existe, si no, usar la actual de la pantalla
            int savedResolutionIndex = PlayerPrefs.GetInt("ResolutionIndex", currentResolutionIndex);

            // Asegurarnos de que el índice guardado sea válido
            if (savedResolutionIndex >= 0 && savedResolutionIndex < filteredResolutions.Count)
            {
                currentResolutionIndex = savedResolutionIndex;
                Resolution savedRes = filteredResolutions[currentResolutionIndex];
                Screen.SetResolution(savedRes.width, savedRes.height, Screen.fullScreen);
            }

            resolutionDropdown.value = currentResolutionIndex;
            resolutionDropdown.RefreshShownValue();
        }

        // 2. Configuración de Audio con PlayerPrefs
        if (masterVolumeSlider != null)
        {
            float savedMaster = PlayerPrefs.GetFloat("MasterVolume", 1f);
            masterVolumeSlider.value = savedMaster;
            ApplyMasterVolume(savedMaster);
            masterVolumeSlider.onValueChanged.AddListener(SetMasterVolume);
        }

        // 3. Configuración del Toggle de Música
        if (musicToggle != null)
        {
            // 1 por defecto (encendido/activado), 0 si está apagado
            int savedMusicToggle = PlayerPrefs.GetInt("MusicToggleState", 1);
            bool isMusicOn = (savedMusicToggle == 1);

            musicToggle.isOn = isMusicOn;
            ApplyMusicToggle(isMusicOn);
            musicToggle.onValueChanged.AddListener(SetMusicToggle);
        }
    }

    // Métodos de Audio (Master)
    public void SetMasterVolume(float volume)
    {
        ApplyMasterVolume(volume);
        PlayerPrefs.SetFloat("MasterVolume", volume);
        PlayerPrefs.Save();
    }

    private void ApplyMasterVolume(float volume)
    {
        // 1. Control global del motor Unity (Afecta a TODOS los sonidos del juego: disparos, pasos, campana, UI, música, etc.)
        AudioListener.volume = Mathf.Clamp01(volume);

        // 2. Si hay un AudioMixer asignado, también lo actualizamos
        if (audioMixer != null)
        {
            float clampedVol = Mathf.Clamp(volume, 0.0001f, 1f);
            float db = (volume <= 0.0001f) ? -80f : Mathf.Log10(clampedVol) * 20f;
            audioMixer.SetFloat("Master", db);
        }
    }

    // Métodos de Audio (Music Toggle)
    public void SetMusicToggle(bool isEnabled)
    {
        ApplyMusicToggle(isEnabled);
        PlayerPrefs.SetInt("MusicToggleState", isEnabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    private void ApplyMusicToggle(bool isEnabled)
    {
        if (audioMixer != null)
        {
            // Si está activado pasa a 0dB (volumen normal), si se desactiva va a -80dB (silencio total)
            float db = isEnabled ? 0f : -80f;
            audioMixer.SetFloat("MusicVolume", db);
        }

        // Sincronizamos también la música del Menú Principal por si no usa AudioMixer
        if (MainMenuController.Instance != null && MainMenuController.Instance.BackgroundMusicSource != null)
        {
            MainMenuController.Instance.BackgroundMusicSource.mute = !isEnabled;
        }
    }

    // Método de Resolución (vincularlo al Dropdown en el OnValueChanged)
    public void SetResolution(int resolutionIndex)
    {
        if (resolutionIndex >= 0 && resolutionIndex < filteredResolutions.Count)
        {
            Resolution resolution = filteredResolutions[resolutionIndex];
            Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreen);

            // Guardar la selección y mostrar aviso en consola
            PlayerPrefs.SetInt("ResolutionIndex", resolutionIndex);
            PlayerPrefs.Save();

            Debug.Log("Cambiando y guardando resolución: " + resolution.width + " x " + resolution.height);
        }
    }
}
