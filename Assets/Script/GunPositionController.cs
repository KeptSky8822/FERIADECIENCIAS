using UnityEngine;

public class GunPositionController : MonoBehaviour
{
    [Header("Posición Inicial (Espera / Duelo)")]
    public Vector3 initialPosition;
    public Vector3 initialRotation;

    [Header("Posición de Disparo")]
    public Vector3 shootPosition;
    public Vector3 shootRotation;

    // Llama a esto desde tu PlayerController o GameManager cuando empiece la fase de disparo
    public void SetShootMode(bool isShooting)
    {
        if (isShooting)
        {
            transform.localPosition = shootPosition;
            transform.localEulerAngles = shootRotation;
        }
        else
        {
            transform.localPosition = initialPosition;
            transform.localEulerAngles = initialRotation;
        }
    }
}