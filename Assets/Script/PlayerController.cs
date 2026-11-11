using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerController : NetworkBehaviour
{
    [Header("Referencias de Audio")]
    [SerializeField] private AudioSource localAudio;    // Exclusivo para disparos
    [SerializeField] private AudioSource effectsAudio;  // Exclusivo para pasos
      private AudioSource deathAudio;    // Exclusivo para el sonido de muerte
    [SerializeField] private AudioClip gunShotSFX;
    [SerializeField] private AudioClip deathSFX;
    [SerializeField] private AudioClip footstepSFX;

    [Header("Ajustes de Audio")]
    [Tooltip("Segundos desde el disparo hasta el quejido. En la animación de muerte el cuerpo llega al suelo a los ~2 s.")]
    [SerializeField] private float deathSoundDelay = 2f;
    [SerializeField] private float deathSoundVolume = 0.8f;

    [Header("Otras Referencias")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private ParticleSystem muzzleFlash;
    [SerializeField] private Animator animator;
    [SerializeField] private GunPositionController gunController;

    [Header("Control Físico Hardware")]
    [SerializeField] private SerialReader serialReader;

    private Coroutine footstepCoroutine;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (DuelNetworkManager.Instance != null)
        {
            DuelNetworkManager.Instance.RegisterPlayer(this);
        }

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (gunController == null)
        {
            gunController = GetComponentInChildren<GunPositionController>();
        }

        // Si no asignaste el localAudio en el Inspector, lo buscamos o lo creamos
        if (localAudio == null)
        {
            localAudio = GetComponent<AudioSource>();
            if (localAudio == null)
            {
                localAudio = gameObject.AddComponent<AudioSource>();
            }
        }

        // Si no asignaste el effectsAudio en el Inspector, lo buscamos o lo creamos automáticamente
        if (effectsAudio == null)
        {
            AudioSource[] audioSources = GetComponents<AudioSource>();
            if (audioSources.Length > 1)
            {
                effectsAudio = audioSources[1];
            }
            else
            {
                effectsAudio = gameObject.AddComponent<AudioSource>();
            }
        }

        // La muerte usa su propia fuente: los pasos se detienen todo el tiempo desde
        // Update() y un AudioSource.Stop() cortaría también el PlayOneShot del quejido.
        if (deathAudio == null)
        {
            deathAudio = CreateDedicatedAudioSource("DeathAudioSource");
        }

        // Si el clip se importó sin "Preload Audio Data", lo cargamos ahora para que
        // no tenga que cargarse/descomprimirse recién cuando suena el quejido.
        EnsureDeathClipLoaded();

        if (playerCamera != null)
        {
            playerCamera.gameObject.SetActive(IsOwner);

            // La escucha de audio de la escena vive en la Main Camera. Si además dejamos
            // activo el AudioListener de la cámara del jugador, Unity ignora uno de los dos
            // y al desactivar al jugador el menú puede quedar sin audio.
            // Usamos el del jugador solo como respaldo si no hay otro listener activo.
            AudioListener playerListener = playerCamera.GetComponent<AudioListener>();
            if (playerListener == null)
            {
                playerListener = GetComponentInChildren<AudioListener>(true);
            }

            if (playerListener != null)
            {
                bool hasOtherActiveListener = false;
                AudioListener[] allListeners = FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude);

                foreach (AudioListener otherListener in allListeners)
                {
                    if (otherListener != null && otherListener != playerListener && otherListener.enabled)
                    {
                        hasOtherActiveListener = true;
                        break;
                    }
                }

                playerListener.enabled = hasOtherActiveListener ? false : IsOwner;
            }
        }

        SetupPositionsFaceToFace();

        if (animator != null)
        {
            ResetAnimatorTriggers();
        }

        // --- CONEXIÓN CON EL HARDWARE (ESP32) ---
        if (IsOwner)
        {
            if (serialReader == null)
            {
                serialReader = FindAnyObjectByType<SerialReader>();
            }

            if (serialReader != null)
            {
                serialReader.OnTriggerPressed += OnShootPressed;
            }
            else
            {
                Debug.LogWarning("[PlayerController] No se encontró el objeto SerialReader en la escena.");
            }
        }
    }

    private void Update()
    {
        if (!IsOwner) return;

        if (DuelNetworkManager.Instance == null ||
            DuelNetworkManager.Instance.currentGameState.Value == DuelNetworkManager.GameState.Lobby)
        {
            StopWalkingSound();
            return;
        }

        DuelNetworkManager.GameState currentState = DuelNetworkManager.Instance.currentGameState.Value;

        if (currentState == DuelNetworkManager.GameState.WalkingAway)
        {
            Vector3 worldDirection = (OwnerClientId == 0) ? Vector3.back : Vector3.forward;
            transform.Translate(worldDirection * 0.8f * Time.deltaTime, Space.World);

            if (footstepCoroutine == null)
            {
                footstepCoroutine = StartCoroutine(PlayFootstepLoop());
            }
        }
        else
        {
            StopWalkingSound();
        }

        if (UIManager.Instance != null && UIManager.Instance.lobbyPanel != null && UIManager.Instance.lobbyPanel.activeSelf)
        {
            return;
        }

        // --- RESPALDO DE TECLADO (TECLA ESPACIO) ---
        // Disponible también en las builds: si el puerto Bluetooth de un jugador no abre,
        // igual puede disparar y no queda en desventaja frente al otro.
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            OnShootPressed();
        }
    }

    private IEnumerator PlayFootstepLoop()
    {
        if (effectsAudio != null && footstepSFX != null)
        {
            effectsAudio.clip = footstepSFX;
            effectsAudio.loop = true;      // Hacemos que se repita en bucle de forma continua
            effectsAudio.Play();
        }

        // Esperamos mientras dure el estado de caminar
        while (DuelNetworkManager.Instance != null &&
               DuelNetworkManager.Instance.currentGameState.Value == DuelNetworkManager.GameState.WalkingAway)
        {
            yield return null; // Espera frame a frame sin relanzar el audio
        }

        StopWalkingSound();
        footstepCoroutine = null;
    }

    private void StopWalkingSound()
    {
        if (footstepCoroutine != null)
        {
            StopCoroutine(footstepCoroutine);
            footstepCoroutine = null;
        }

        // Solo detenemos la fuente si hay pasos sonando: el disparo va por localAudio
        // y el quejido por deathAudio, así que acá no se corta nada de eso.
        if (effectsAudio != null)
        {
            if (effectsAudio.loop || (effectsAudio.isPlaying && effectsAudio.clip == footstepSFX))
            {
                effectsAudio.Stop();
            }

            effectsAudio.loop = false;
        }
    }

    /// <summary>
    /// Detiene de inmediato todos los sonidos y corrutinas del jugador (pasos en loop, disparos y quejidos agendados).
    /// </summary>
    public void StopAllAudio()
    {
        StopWalkingSound();
        StopAllCoroutines();

        if (localAudio != null && localAudio.isPlaying)
        {
            localAudio.Stop();
        }

        if (effectsAudio != null)
        {
            effectsAudio.Stop();
            effectsAudio.loop = false;
        }

        if (deathAudio != null)
        {
            deathAudio.Stop();
            deathAudio.clip = null;
        }
    }

    private void OnDisable()
    {
        StopAllAudio();
    }

    private AudioSource CreateDedicatedAudioSource(string name)
    {
        // Va en un hijo para no alterar el orden de GetComponents<AudioSource>()
        // que se usa más arriba para resolver effectsAudio.
        GameObject audioObject = new GameObject(name);
        audioObject.transform.SetParent(transform, false);

        AudioSource source = audioObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f; // 2D, igual que el resto de efectos del jugador
        source.priority = 0;      // Máxima prioridad: ninguna otra fuente puede robarla
        source.dopplerLevel = 0f; // Sin Doppler (es un efecto 2D)
        source.ignoreListenerPause = true;
        return source;
    }

    public void SetupPositionsFaceToFace()
    {
        if (OwnerClientId == 0)
        {
            transform.position = new Vector3(0, 0, -2);
            transform.rotation = Quaternion.Euler(0, 0, 0);
        }
        else
        {
            transform.position = new Vector3(0, 0, 2);
            transform.rotation = Quaternion.Euler(0, 180, 0);
        }

        NivelarCamaraLocal();
    }

    public void GirarEspaldaConEspalda()
    {
        if (OwnerClientId == 0)
        {
            transform.rotation = Quaternion.Euler(0, 180, 0);
        }
        else
        {
            transform.rotation = Quaternion.Euler(0, 0, 0);
        }

        NivelarCamaraLocal();
    }

    public void GirarHaciaRival()
    {
        Vector3 targetPosition = (OwnerClientId == 0) ? new Vector3(0, 0, 2) : new Vector3(0, 0, -2);
        targetPosition.y = transform.position.y;
        transform.LookAt(targetPosition);

        NivelarCamaraLocal();
    }

    private void NivelarCamaraLocal()
    {
        if (playerCamera != null && IsOwner)
        {
            playerCamera.transform.localPosition = new Vector3(0f, 0.05f, 0.1f);
            playerCamera.transform.localRotation = Quaternion.identity;
            playerCamera.fieldOfView = 75f;
            playerCamera.nearClipPlane = 0.01f;
        }
    }

    public void PlayAnimation(string triggerName)
    {
        if (animator == null)
        {
            Debug.LogError($"[{gameObject.name}] ¡El componente Animator no está asignado!");
            return;
        }

        string stateToPlay = triggerName;

        switch (triggerName)
        {
            case "Start_FaceToFace":
                SetupPositionsFaceToFace();
                ResetAnimatorTriggers();
                if (gunController != null) gunController.SetShootMode(false);
                stateToPlay = "Anim_BackToBack";
                break;

            case "Anim_BackToBack":
                GirarEspaldaConEspalda();
                if (gunController != null) gunController.SetShootMode(false);
                stateToPlay = "Anim_BackToBack";
                break;

            case "Anim_Turn_Ready":
                GirarHaciaRival();
                stateToPlay = "Anim_Turn_Ready";
                break;

            case "Anim_WalkingAway":
                stateToPlay = "Anim_WalkingAway";
                break;

            case "Anim_FastDraw_Shoot":
                StopWalkingSound();
                StopAllCoroutines(); // por si quedó pendiente el giro de un disparo anterior
                StartCoroutine(TurnAndShootRoutine());
                if (gunController != null) gunController.SetShootMode(true);

                // Si no soy el dueño, me aseguro de que el disparo y fogonazo del rival suenen y se vean
                if (!IsOwner)
                {
                    PlayGunShotEffects();
                }
                return;

            case "Anim_GetShot_Death":
                StopWalkingSound(); // el loop de pasos no debe mezclarse con el quejido
                PlayDeathSound();
                stateToPlay = "Anim_GetShot_Death";
                break;

            case "Anim_Foul_Disqualified":
                StopWalkingSound();
                stateToPlay = "Anim_Foul_Disqualified";
                break;
        }

        animator.Play(stateToPlay, 0, 0f);
    }

    private void PlayDeathSound()
    {
        if (deathSFX == null || deathAudio == null) return;

        // Nos aseguramos de que el clip esté en memoria antes de agendarlo.
        EnsureDeathClipLoaded();

        // Agendamos el audio en la propia fuente (no en una corrutina): DuelNetworkManager
        // desactiva los PlayerController al terminar el match y una corrutina pendiente
        // se cancelaría, dejando el tiro final sin sonido.
        deathAudio.Stop(); // cancela un agendado anterior, si lo hubiera
        deathAudio.clip = deathSFX;
        deathAudio.volume = deathSoundVolume;
        deathAudio.priority = 0;          // No queremos que otra fuente la robe
        deathAudio.spatialBlend = 0f;     // 2D
        deathAudio.dopplerLevel = 0f;
        deathAudio.loop = false;
        deathAudio.ignoreListenerPause = true;
        deathAudio.PlayDelayed(deathSoundDelay);
    }

    private void EnsureDeathClipLoaded()
    {
        if (deathSFX != null && !deathSFX.preloadAudioData)
        {
            deathSFX.LoadAudioData();
        }
    }

    private IEnumerator TurnAndShootRoutine()
    {
        GirarHaciaRival();

        if (animator != null)
        {
            animator.Play("Anim_FastDraw_Shoot", 0, 0f);
        }

        yield return null;
        GirarHaciaRival();
    }

    private void ResetAnimatorTriggers()
    {
        if (animator == null) return;

        animator.ResetTrigger("Anim_GetShot_Death");
        animator.ResetTrigger("Anim_Foul_Disqualified");
        animator.ResetTrigger("Anim_Turn_Ready");
        animator.ResetTrigger("Anim_WalkingAway");
        animator.ResetTrigger("Anim_FastDraw_Shoot");
        animator.ResetTrigger("Anim_BackToBack");
    }

    /// <summary>
    /// Invocado cuando el hardware registra una pulsación válida (gatillo + orientación)
    /// o mediante la tecla de espacio en el Unity Editor.
    /// </summary>
    private void OnShootPressed()
    {
        if (!IsOwner) return;

        if (DuelNetworkManager.Instance != null)
        {
            DuelNetworkManager.GameState currentState = DuelNetworkManager.Instance.currentGameState.Value;

            if (currentState != DuelNetworkManager.GameState.ReadyToShoot &&
                currentState != DuelNetworkManager.GameState.WalkingAway)
            {
                return;
            }
        }

        // Medimos la reacción antes de animaciones, audio y efectos: es el instante real
        // en que el jugador apretó el gatillo. Igual para host y cliente.
        float localReaction = 0f;
        if (DuelNetworkManager.Instance != null)
        {
            localReaction = DuelNetworkManager.Instance.GetLocalReactionTime();
        }

        // 1. Detenemos los pasos al instante
        StopWalkingSound();

        // --- PREDICCIÓN VISUAL LOCAL ---
        if (gunController != null)
        {
            gunController.SetShootMode(true);
        }

        if (animator != null)
        {
            StopAllCoroutines();
            footstepCoroutine = null;
            StartCoroutine(TurnAndShootRoutine());
        }

        // 2. Reproducimos el disparo en su propio canal (localAudio) y el fogonazo
        PlayGunShotEffects();

        if (DuelNetworkManager.Instance != null)
        {
            DuelNetworkManager.Instance.SubmitShotServerRpc(localReaction);
        }
    }

    /// <summary>
    /// Reproduce el efecto sonoro del disparo y el fogonazo visual del arma.
    /// </summary>
    public void PlayGunShotEffects()
    {
        StopWalkingSound();

        if (localAudio != null && gunShotSFX != null)
        {
            localAudio.PlayOneShot(gunShotSFX);
        }

        if (muzzleFlash != null)
        {
            muzzleFlash.Play();
        }
    }

    /// <summary>
    /// Invocado por RPC cuando el otro jugador dispara (para que ambos escuchen el tiro y vean el fogonazo).
    /// </summary>
    public void PlayRemoteShot()
    {
        if (IsOwner) return; // El dueño ya lo reprodujo de inmediato al disparar

        PlayGunShotEffects();

        if (gunController != null)
        {
            gunController.SetShootMode(true);
        }
    }

    /// <summary>
    /// Aplica el reset en este dispositivo. Lo invoca DuelNetworkManager desde su RPC,
    /// que ya se ejecuta en todos los jugadores (incluido el host).
    /// </summary>
    public void ResetPlayerStateLocal()
    {
        enabled = true;
        StopWalkingSound();
        if (localAudio != null) localAudio.Stop();
        if (effectsAudio != null) effectsAudio.Stop();
        // NO tocamos deathAudio: si el quejido todavía está sonando (ronda no final)
        // cortarlo a mitad suena a audio "trabado". PlayDeathSound ya hace Stop antes
        // de agendar el siguiente, así que no se puede superponer.

        SetupPositionsFaceToFace();

        if (gunController != null)
        {
            gunController.SetShootMode(false);
        }

        if (animator != null)
        {
            ResetAnimatorTriggers();
            animator.Rebind();
            animator.Update(0f);
            PlayAnimation("Start_FaceToFace");
        }

        if (IsOwner)
        {
            NivelarCamaraLocal();
        }
    }

    public void ResetMuzzleFlash()
    {
        if (muzzleFlash != null)
        {
            muzzleFlash.Stop();
            muzzleFlash.Clear();
        }
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        StopAllAudio();

        if (DuelNetworkManager.Instance != null)
        {
            DuelNetworkManager.Instance.UnregisterPlayer(this);
        }

        // Limpieza de eventos
        if (IsOwner && serialReader != null)
        {
            serialReader.OnTriggerPressed -= OnShootPressed;
        }
    }
}