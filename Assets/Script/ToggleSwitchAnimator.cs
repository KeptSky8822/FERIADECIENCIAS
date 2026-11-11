using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Toggle))]
public class ToggleSwitchAnimator : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private RectTransform handleTransform; // El círculo que se desliza
    [SerializeField] private float slideDistance = 30f;     // Pixeles que se mueve hacia la derecha
    [SerializeField] private float animationSpeed = 10f;    // Velocidad de la animación

    [Header("Colores (Opcional)")]
    [SerializeField] private Image backgroundImage;         // La pista de fondo
    [SerializeField] private Color colorOff = Color.gray;
    [SerializeField] private Color colorOn = Color.green;

    private Toggle toggle;
    private Vector2 targetHandlePosition;
    private Vector2 initialHandlePosition;

    private void Awake()
    {
        toggle = GetComponent<Toggle>();

        if (handleTransform != null)
        {
            initialHandlePosition = handleTransform.anchoredPosition;
            targetHandlePosition = initialHandlePosition;
        }

        // Suscribirse al cambio del Toggle
        toggle.onValueChanged.AddListener(OnToggleValueChanged);

        // Configurar estado inicial sin animación al arrancar
        UpdateVisuals(toggle.isOn, true);
    }

    private void Update()
    {
        // Mover suavemente el círculo (efecto deslizante fluido)
        if (handleTransform != null)
        {
            handleTransform.anchoredPosition = Vector2.Lerp(
                handleTransform.anchoredPosition,
                targetHandlePosition,
                Time.deltaTime * animationSpeed
            );
        }
    }

    private void OnToggleValueChanged(bool isOn)
    {
        UpdateVisuals(isOn, false);
    }

    private void UpdateVisuals(bool isOn, bool instant)
    {
        // Calcular la posición objetivo del círculo
        if (handleTransform != null)
        {
            targetHandlePosition = isOn
                ? initialHandlePosition + new Vector2(slideDistance, 0f)
                : initialHandlePosition;

            if (instant)
            {
                handleTransform.anchoredPosition = targetHandlePosition;
            }
        }

        // Cambiar el color del fondo si está asignado
        if (backgroundImage != null)
        {
            backgroundImage.color = isOn ? colorOn : colorOff;
        }
    }

    private void OnDestroy()
    {
        if (toggle != null)
        {
            toggle.onValueChanged.RemoveListener(OnToggleValueChanged);
        }
    }
}