using System;
using System.Collections.Concurrent;
using System.IO.Ports;
using System.Threading;
using UnityEngine;

public class SerialReader : MonoBehaviour
{
    [Header("Configuración COM")]
    public string portName = "COM3"; // Cambiar al puerto correspondiente
    public int baudRate = 9600;

    private SerialPort _serialPort;
    private Thread _readThread;
    private bool _isRunning = false;

    // Cola segura para transferir eventos del hilo secundario al Main Thread
    private readonly ConcurrentQueue<string> _messageQueue = new ConcurrentQueue<string>();

    public event Action OnTriggerPressed;

    void Start()
    {
        OpenConnection();
    }

    public void OpenConnection()
    {
        try
        {
            _serialPort = new SerialPort(portName, baudRate);
            _serialPort.ReadTimeout = 50;
            _serialPort.Open();
            _isRunning = true;

            // Iniciar lectura en un hilo separado
            _readThread = new Thread(ReadSerial);
            _readThread.Start();
            Debug.Log("Puerto Serial abierto con éxito.");
        }
        catch (Exception e)
        {
            Debug.LogError($"Error al abrir puerto serial: {e.Message}");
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
                Debug.LogWarning($"Error en lectura serial: {e.Message}");
            }
        }
    }

    void Update()
    {
        // Procesar la cola en el Main Thread de Unity
        while (_messageQueue.TryDequeue(out string message))
        {
            ProcessMessage(message);
        }
    }

    private void ProcessMessage(string message)
    {
        // El microcontrolador envía la señal del gatillo
        if (message == "TRIGGER" || message == "P_SHOT")
        {
            OnTriggerPressed?.Invoke();
        }
    }

    void OnDestroy()
    {
        _isRunning = false;
        if (_readThread != null && _readThread.IsAlive) _readThread.Join();
        if (_serialPort != null && _serialPort.IsOpen) _serialPort.Close();
    }
}