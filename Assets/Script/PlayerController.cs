using Unity.Netcode;
using UnityEngine;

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

        // Activar la cámara solo para el jugador local
        if (playerCamera != null)
        {
            playerCamera.gameObject.SetActive(IsOwner);
        }

        SetupPositionsFaceToFace();

        if (animator != null)
        {
            ResetAnimatorTriggers();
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
            playerCamera.transform.localPosition = new Vector3(0, 1.6f, 0.2f);
            playerCamera.transform.localRotation = Quaternion.identity; // Mantener la cámara recta (Z=0)
        }
    }

    public void PlayAnimation(string triggerName)
    {
        if (animator == null) return;

        switch (triggerName)
        {
            case "Start_FaceToFace":
                SetupPositionsFaceToFace();
                ResetAnimatorTriggers();
                break;

            case "Anim_BackToBack":
                GirarEspaldaConEspalda();
                animator.SetTrigger("Anim_BackToBack");
                break;

            case "Anim_Turn_Ready":
                GirarHaciaRival();
                animator.SetTrigger("Anim_Turn_Ready");
                break;

            default:
                animator.SetTrigger(triggerName);
                break;
        }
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

        if (localAudio != null && gunShotSFX != null)
        {
            localAudio.PlayOneShot(gunShotSFX);
        }

        if (muzzleFlash != null)
        {
            muzzleFlash.Play();
        }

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