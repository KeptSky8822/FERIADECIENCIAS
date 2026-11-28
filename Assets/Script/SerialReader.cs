using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Threading;
using UnityEngine;

public class SerialReader : MonoBehaviour
{
    [Header("Configuración Bluetooth COM")]
    public string portName = "COM5"; // Cambiar al puerto COM virtual asignado por el Bluetooth de Windows
    public int baudRate = 115200;    // Debe coincidir con la ESP32 (115200)

    [Header("Valores Recibidos")]
    public int buttonState = 0;
    public float accX = 0f;
    public float accY = 0f;
    public float accZ = 0f;

    [Header("Límites para detectar si apunta a la pantalla")]
    [Tooltip("Límite inferior para el eje de inclinación")]
    public float minScreenAngle = -4.0f;
    [Tooltip("Límite superior para el eje de inclinación")]
    public float maxScreenAngle = 4.0f;

    private SerialPort _serialPort;
    private Thread _readThread;
    private bool _isRunning = false;

    private readonly ConcurrentQueue<string> _messageQueue = new ConcurrentQueue<string>();

    // Eventos para tu lógica de disparo
    public event Action OnTriggerPressed;
    public event Action OnBlockedShotPressed; // Opcional: Para reproducir un sonido de "bloqueado"

    private int _lastButtonState = 0;

    void Start()
    {
        OpenConnection();
    }

    public void OpenConnection()
    {
        CargarPuertoDesdeArchivo();

        try
        {
            _serialPort = new SerialPort(portName, baudRate);
            _serialPort.ReadTimeout = 50;
            _serialPort.Open();
            _isRunning = true;

            _readThread = new Thread(ReadSerial);
            _readThread.IsBackground = true;
            _readThread.Start();
            Debug.Log($"Puerto Serial Bluetooth ({portName}) abierto con éxito.");
        }
        catch (System.IO.IOException)
        {
            Debug.LogWarning($"El puerto Bluetooth ({portName}) está ocupado o no disponible. Esta ventana utilizará la barra espaciadora como respaldo.");
        }
        catch (System.UnauthorizedAccessException)
        {
            Debug.LogWarning($"Acceso denegado al puerto Bluetooth ({portName}). Esta ventana utilizará la barra espaciadora como respaldo.");
        }
        catch (Exception e)
        {
            Debug.LogError($"Error al abrir puerto Bluetooth ({portName}): {e.Message}");
        }
    }

    /// <summary>
    /// Lee el puerto COM desde puerto_com.txt (o com.txt) ubicado junto a config.txt.
    /// Si no existe, lo genera automáticamente con el puerto por defecto (COM5).
    /// </summary>
    private void CargarPuertoDesdeArchivo()
    {
        string rutaArchivo = Path.Combine(Application.dataPath, "../puerto_com.txt");
        string rutaAlternativa = Path.Combine(Application.dataPath, "../com.txt");

        try
        {
            string rutaAUsar = null;
            if (File.Exists(rutaArchivo))
            {
                rutaAUsar = rutaArchivo;
            }
            else if (File.Exists(rutaAlternativa))
            {
                rutaAUsar = rutaAlternativa;
            }

            if (rutaAUsar != null)
            {
                string puertoLeido = File.ReadAllText(rutaAUsar).Trim();
                if (!string.IsNullOrEmpty(puertoLeido))
                {
                    // Si el usuario puso solo el número (ej: "5"), lo convertimos a "COM5"
                    if (int.TryParse(puertoLeido, out int numCom))
                    {
                        portName = "COM" + numCom;
                    }
                    else
                    {
                        portName = puertoLeido.ToUpper();
                    }
                    Debug.Log($"[SerialReader] Puerto Bluetooth cargado desde {Path.GetFileName(rutaAUsar)}: {portName}");
                }
            }
            else
            {
                File.WriteAllText(rutaArchivo, portName);
                Debug.Log($"[SerialReader] Archivo {Path.GetFileName(rutaArchivo)} creado con el puerto por defecto: {portName}");
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[SerialReader] No se pudo leer o crear puerto_com.txt: {e.Message}");
        }
    }

    private void ReadSerial()
    {
        while (_isRunning && _serialPort != null && _serialPort.IsOpen)
        {
            try
            {
                string line = _serialPort.ReadLine().Trim();
                if (!string.IsNullOrEmpty(line))
                {
                    _messageQueue.Enqueue(line);
                }
            }
            catch (TimeoutException) { }
            catch (Exception e)
            {
                Debug.LogWarning($"Error en lectura Bluetooth: {e.Message}");
            }
        }
    }

    void Update()
    {
        while (_messageQueue.TryDequeue(out string message))
        {
            ProcessMessage(message);
        }
    }

    private void ProcessMessage(string message)
    {
        // Formato esperado enviado por el ESP32: "BOTON,ACC_X,ACC_Y,ACC_Z"
        string[] tokens = message.Split(',');

        if (tokens.Length >= 4)
        {
            if (int.TryParse(tokens[0].Trim(), out int newButtonState) &&
                float.TryParse(tokens[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(tokens[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                float.TryParse(tokens[3].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
            {
                buttonState = newButtonState;
                accX = x;
                accY = y;
                accZ = z;

                // Detección de flanco ascendente (momento exacto en que se presiona el botón)
                if (buttonState == 1 && _lastButtonState == 0)
                {
                    // Evaluar si apunta a la pantalla según el eje seleccionado (ejemplo: Eje Z)
                    if (IsAimingAtScreen()) 
                    {
                        OnTriggerPressed?.Invoke();
                    }
                    else
                    {
                        OnBlockedShotPressed?.Invoke();
                        Debug.Log("Disparo bloqueado: Apuntando fuera de la pantalla (al suelo).");
                    }
                }

                _lastButtonState = buttonState;
            }
        }
    }

    private bool IsAimingAtScreen()
    {
        return accZ >= minScreenAngle && accZ <= maxScreenAngle;
    }

    void OnDestroy()
    {
        _isRunning = false;
        if (_readThread != null && _readThread.IsAlive)
        {
            _readThread.Join(500); // Espera limpia del hilo
        }
        if (_serialPort != null && _serialPort.IsOpen)
        {
            _serialPort.Close();
        }
    }
}
