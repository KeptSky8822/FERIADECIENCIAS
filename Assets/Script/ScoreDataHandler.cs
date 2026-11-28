using System.Collections.Generic;
using System.IO;
using UnityEngine;

[System.Serializable]
public class ScoreEntry
{
    public string playerName;
    public float bestTime;
    public string status; // Mostrará "N/A" o el tiempo en segundos (ej. "0.245s")
}

[System.Serializable]
public class LeaderboardData
{
    public List<ScoreEntry> entries = new List<ScoreEntry>();
}

public static class ScoreDataHandler
{
    private static string sharedPath;
    private static string localPath;

    private static string GetSharedPath()
    {
        if (!string.IsNullOrEmpty(sharedPath)) return sharedPath;

        string configPath = Path.Combine(Application.dataPath, "../config.txt");
        string hostIp = "127.0.0.1";

        try
        {
            if (File.Exists(configPath))
            {
                string ipLeida = File.ReadAllText(configPath).Trim();
                if (!string.IsNullOrEmpty(ipLeida))
                {
                    hostIp = ipLeida;
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("No se pudo leer config.txt para ruta compartida: " + e.Message);
        }

        sharedPath = "\\\\" + hostIp + "\\RankingCompartido\\duel_leaderboard.json";
        return sharedPath;
    }

    private static string GetLocalPath()
    {
        if (!string.IsNullOrEmpty(localPath)) return localPath;
        localPath = Path.Combine(Application.persistentDataPath, "duel_leaderboard.json");
        return localPath;
    }

    private static string GetFilePath()
    {
        // 1) Fallback directo para pruebas en la misma PC
        string directPath = @"C:\RankingCompartido\duel_leaderboard.json";
        try
        {
            string directDir = Path.GetDirectoryName(directPath);
            if (!string.IsNullOrEmpty(directDir) && Directory.Exists(directDir))
            {
                return directPath;
            }
        }
        catch
        {
        }

        // 2) Intentar usar ruta compartida por red (\\IP\RankingCompartido\)
        string shared = GetSharedPath();
        try
        {
            string dir = Path.GetDirectoryName(shared);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                return shared;
            }
        }
        catch
        {
        }

        // 3) Fallback a ruta local
        return GetLocalPath();
    }

    public static void SaveScore(string playerName, float time)
    {
        try
        {
            LeaderboardData data = LoadLeaderboard();

            bool isValidTime = time > 0f;
            string statusDisplay = isValidTime ? time.ToString("F3") + "s" : "N/A";

            data.entries.Add(new ScoreEntry
            {
                playerName = playerName,
                bestTime = time,
                status = statusDisplay
            });

            data.entries.Sort((a, b) => {
                bool aValid = a.bestTime > 0f;
                bool bValid = b.bestTime > 0f;
                if (aValid && bValid) return a.bestTime.CompareTo(b.bestTime);
                if (aValid && !bValid) return -1;
                if (!aValid && bValid) return 1;
                return 0;
            });

            if (data.entries.Count > 15)
            {
                data.entries.RemoveRange(15, data.entries.Count - 15);
            }

            string json = JsonUtility.ToJson(data, true);

            // 1) Guardar SIEMPRE en almacenamiento local primero (garantiza que no se pierda nada si la red falla)
            try
            {
                string localPath = GetLocalPath();
                string localDir = Path.GetDirectoryName(localPath);
                if (!string.IsNullOrEmpty(localDir) && !Directory.Exists(localDir))
                {
                    Directory.CreateDirectory(localDir);
                }
                File.WriteAllText(localPath, json);
                Debug.Log($"[ScoreDataHandler] Guardado local exitoso: {playerName} - {statusDisplay}");
            }
            catch (System.Exception localEx)
            {
                Debug.LogWarning("[ScoreDataHandler] No se pudo guardar copia local: " + localEx.Message);
            }

            // 2) Guardar en ruta compartida o carpeta directa si es distinta a la local
            string targetPath = GetFilePath();
            if (!string.IsNullOrEmpty(targetPath) && targetPath != GetLocalPath())
            {
                try
                {
                    string dirPath = Path.GetDirectoryName(targetPath);
                    if (!string.IsNullOrEmpty(dirPath) && !Directory.Exists(dirPath))
                    {
                        Directory.CreateDirectory(dirPath);
                    }
                    File.WriteAllText(targetPath, json);
                    Debug.Log($"[ScoreDataHandler] Guardado en ranking compartido exitoso: {targetPath}");
                }
                catch (System.Exception netEx)
                {
                    Debug.LogWarning("[ScoreDataHandler] No se pudo escribir en ruta compartida (" + targetPath + "): " + netEx.Message);
                }
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("Error al guardar el JSON: " + e.Message);
        }
    }

    public static LeaderboardData LoadLeaderboard()
    {
        string directPath = @"C:\RankingCompartido\duel_leaderboard.json";
        try
        {
            if (File.Exists(directPath))
            {
                string json = File.ReadAllText(directPath);
                LeaderboardData data = JsonUtility.FromJson<LeaderboardData>(json);
                if (data != null) return data;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("No se pudo leer desde C:\\RankingCompartido\\: " + e.Message);
        }

        string shared = GetSharedPath();
        try
        {
            if (File.Exists(shared))
            {
                string json = File.ReadAllText(shared);
                LeaderboardData data = JsonUtility.FromJson<LeaderboardData>(json);
                if (data != null) return data;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("No se pudo leer desde ruta compartida: " + e.Message);
        }

        string local = GetLocalPath();
        if (File.Exists(local))
        {
            try
            {
                string json = File.ReadAllText(local);
                return JsonUtility.FromJson<LeaderboardData>(json) ?? new LeaderboardData();
            }
            catch
            {
            }
        }

        return new LeaderboardData();
    }
}