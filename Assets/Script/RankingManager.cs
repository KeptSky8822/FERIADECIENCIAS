using UnityEngine;
using TMPro;

public class RankingManager : MonoBehaviour
{
    [Header("Referencias de UI")]
    public GameObject itemPrefab;     // El prefab de la fila (debe tener 3 textos: Posición, Nombre, Tiempo)
    public Transform contentPanel;    // Arrastra aquí el objeto 'Content' de tu Scroll View

    [Header("Colores del Podio")]
    [SerializeField] private Color goldColor = new Color(1f, 0.84f, 0f, 1f);
    [SerializeField] private Color silverColor = new Color(0.75f, 0.75f, 0.75f, 1f);
    [SerializeField] private Color bronzeColor = new Color(0.8f, 0.5f, 0.2f, 1f);
    [SerializeField] private Color normalTextColor = Color.white;

    [Header("Actualización Automática (Pantalla Paralela / TV Público)")]
    [Tooltip("Si está activo, recarga automáticamente el archivo de puntajes cada X segundos.")]
    [SerializeField] private bool autoActualizar = true;
    [SerializeField] private float intervaloSegundos = 3f;

    void OnEnable()
    {
        // Se ejecuta cada vez que abres el panel del ranking
        CargarYMostrarRanking();

        if (autoActualizar)
        {
            InvokeRepeating(nameof(CargarYMostrarRanking), intervaloSegundos, intervaloSegundos);
        }
    }

    void OnDisable()
    {
        CancelInvoke(nameof(CargarYMostrarRanking));
    }

    public void CargarYMostrarRanking()
    {
        if (contentPanel == null || itemPrefab == null)
        {
            Debug.LogWarning("Falta asignar el Content Panel o el Item Prefab en el Inspector.");
            return;
        }

        // Limpiamos filas anteriores
        foreach (Transform child in contentPanel)
        {
            Destroy(child.gameObject);
        }

        // Cargamos los datos
        LeaderboardData leaderboard = ScoreDataHandler.LoadLeaderboard();

        int posicion = 1;
        int maxMostrar = 10; // Límite máximo para mostrar en pantalla

        // Recorremos las entradas, pero nos detenemos al llegar a 10 (o si hay menos de 10, muestra todos los disponibles)
        foreach (var entry in leaderboard.entries)
        {
            if (posicion > maxMostrar) break; // Corta el bucle si ya pasamos los 10 primeros

            GameObject nuevoItem = Instantiate(itemPrefab, contentPanel);

            TextMeshProUGUI[] textos = nuevoItem.GetComponentsInChildren<TextMeshProUGUI>();

            if (textos.Length >= 3)
            {
                textos[0].text = posicion.ToString();       // 1, 2, 3... 10
                textos[1].text = entry.playerName;          // Nombre del vaquero
                               textos[2].text = entry.status;              // Tiempo
            }

            AplicarEstiloPodio(nuevoItem, posicion);

            posicion++;
        }
    }

    private void AplicarEstiloPodio(GameObject fila, int posicion)
    {
        TextMeshProUGUI[] textos = fila.GetComponentsInChildren<TextMeshProUGUI>();
        if (textos.Length < 3) return;

        if (posicion == 1)
        {
            textos[0].color = goldColor;
            textos[0].fontSize = 42;
            textos[0].fontStyle = FontStyles.Bold;

            textos[1].color = goldColor;
            textos[1].fontStyle = FontStyles.Bold;

            textos[2].color = goldColor;
            textos[2].fontStyle = FontStyles.Bold;
        }
        else if (posicion == 2)
        {
            textos[0].color = silverColor;
            textos[0].fontSize = 38;
            textos[0].fontStyle = FontStyles.Bold;

            textos[1].color = silverColor;
            textos[1].fontStyle = FontStyles.Bold;

            textos[2].color = silverColor;
            textos[2].fontStyle = FontStyles.Bold;
        }
        else if (posicion == 3)
        {
            textos[0].color = bronzeColor;
            textos[0].fontSize = 34;
            textos[0].fontStyle = FontStyles.Bold;

            textos[1].color = bronzeColor;
            textos[1].fontStyle = FontStyles.Bold;

            textos[2].color = bronzeColor;
            textos[2].fontStyle = FontStyles.Bold;
        }
        else
        {
            textos[0].color = normalTextColor;
            textos[1].color = normalTextColor;
            textos[2].color = normalTextColor;
            textos[0].fontSize = 26;
        }
    }
}