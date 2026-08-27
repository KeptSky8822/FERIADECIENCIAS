using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : NetworkBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private AudioSource localAudio;
    [SerializeField] private AudioClip gunShotSFX;
    [SerializeField] private ParticleSystem muzzleFlash;
    [SerializeField] private Animator animator;

    private SerialReader _serialReader;

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        // 1. Activar cámara y AudioListener ÚNICAMENTE para el jugador local
        if (playerCamera != null)
        {
            playerCamera.gameObject.SetActive(IsOwner);

            // Buscar el AudioListener en la cámara o en los hijos
            AudioListener listener = playerCamera.GetComponent<AudioListener>();
            if (listener == null)
            {
                listener = GetComponentInChildren<AudioListener>();
            }

            // Activar solo si somos el jugador local (IsOwner)
            if (listener != null)
            {
                listener.enabled = IsOwner;
            }
        }

        // 2. Colocar en la posición inicial del duelo (Cara a Cara)
        SetupPositionsFaceToFace();

        // 3. Limpiar triggers del Animator
        if (animator != null)
        {
            ResetAnimatorTriggers();
        }
    }

    private void Update()
    {
        // Solo el jugador local puede emitir el disparo
        if (!IsOwner) return;

        // NUEVO INPUT SYSTEM: Probar disparo con la tecla Espacio
        if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            OnShootPressed();
        }
    }

    // Posición inicial: CARA A CARA
    public void SetupPositionsFaceToFace()
    {
        if (OwnerClientId == 0)
        {
            transform.position = new Vector3(0, 0, -2);
            transform.rotation = Quaternion.Euler(0, 0, 0); // Mirando hacia +Z (al rival)
        }
        else
        {
            transform.position = new Vector3(0, 0, 2);
            transform.rotation = Quaternion.Euler(0, 180, 0); // Mirando hacia -Z (al rival)
        }

        NivelarCamaraLocal();
    }

    // Girar para quedar ESPALDA CON ESPALDA
    public void GirarEspaldaConEspalda()
    {
        if (OwnerClientId == 0)
        {
            transform.rotation = Quaternion.Euler(0, 180, 0); // Mirando hacia -Z
        }
        else
        {
            transform.rotation = Quaternion.Euler(0, 0, 0); // Mirando hacia +Z
        }

        NivelarCamaraLocal();
    }

    // Girar para DARSE LA VUELTA Y DISPARAR AL RIVAL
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
            // 1. Acercar la cámara al plano de las manos/pecho.
            // Ajustamos la posición local: X=0 (centro), Y=1.45f (un poco más bajo que los ojos), Z=0.45f (acercar al frente).
            // Estos valores dependen de la escala de tu modelo; ajusta Z hasta ver las manos.
            playerCamera.transform.localPosition = new Vector3(0f, 1.45f, 0.45f);

            // 2. Mantener la cámara recta.
            playerCamera.transform.localRotation = Quaternion.identity;

            // 3. (Opcional) Ajustar el Campo de Visión (Field of View).
            // Un FoV más bajo (por ejemplo, 50-60) ayuda a ver mejor los detalles cercanos de las manos y el arma.
            playerCamera.fieldOfView = 50f;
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
                stateToPlay = "Anim_BackToBack";
                break;

            case "Anim_BackToBack":
                GirarEspaldaConEspalda();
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
                stateToPlay = "Anim_FastDraw_Shoot";
                break;

            case "Anim_GetShot_Death":
                stateToPlay = "Anim_GetShot_Death";
                break;

            case "Anim_Foul_Disqualified":
                stateToPlay = "Anim_Foul_Disqualified";
                break;
        }

        Debug.Log($"[{gameObject.name}] Reproduciendo animación: {stateToPlay}");

        // CAMBIO AQUÍ: Usamos Play o CrossFade directo sin forzar la capa 0
        animator.Play(stateToPlay, -1, 0f);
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

    private void OnShootPressed()
    {
        if (!IsOwner) return;

        // Feedback de audio y efecto visual
        if (localAudio != null && gunShotSFX != null)
        {
            localAudio.PlayOneShot(gunShotSFX);
        }

        if (muzzleFlash != null)
        {
            muzzleFlash.Play();
        }

        // Enviar disparo al servidor con la marca de tiempo de la red
        double currentNetworkTime = NetworkManager.Singleton.ServerTime.Time;
        DuelNetworkManager.Instance.SubmitShotServerRpc(OwnerClientId, currentNetworkTime);
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        if (IsOwner && _serialReader != null)
        {
            _serialReader.OnTriggerPressed -= OnShootPressed;
        }
    }
}