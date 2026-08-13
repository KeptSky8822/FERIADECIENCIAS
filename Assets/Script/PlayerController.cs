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
        _serialReader = FindAnyObjectByType<SerialReader>(); ;

        if (IsOwner)
        {
            // Activar solo la cámara propia[cite: 1]
            playerCamera.gameObject.SetActive(true);
            if (_serialReader != null)
            {
                _serialReader.OnTriggerPressed += OnShootPressed;
            }
        }
        else
        {
            playerCamera.gameObject.SetActive(false);
        }

        SetupPositions();
    }

    private void SetupPositions()
    {
        // Posicionar avatares cara a cara/espalda con espalda según el ID del jugador[cite: 1]
        if (OwnerClientId == 0)
        {
            transform.position = new Vector3(0, 0, -2);
            transform.rotation = Quaternion.Euler(0, 0, 0); // Mirando al frente
        }
        else
        {
            transform.position = new Vector3(0, 0, 2);
            transform.rotation = Quaternion.Euler(0, 180, 0); // Mirando opuesto
        }
    }

    private void OnShootPressed()
    {
        if (!IsOwner) return;

        // Feedback de audio e impacto local instantáneo (<5 ms)[cite: 1]
        localAudio.PlayOneShot(gunShotSFX);
        if (muzzleFlash != null) muzzleFlash.Play();

        // Enviar disparo al servidor con la marca de tiempo de red[cite: 1]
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