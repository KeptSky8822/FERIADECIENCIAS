using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class DuelNetworkManager : NetworkBehaviour
{
    public static DuelNetworkManager Instance;

    public NetworkVariable<GameState> currentGameState = new NetworkVariable<GameState>(GameState.Lobby);

    public enum GameState
    {
        Lobby,
        BackToBack,
        WalkingAway,
        ReadyToShoot,
        Ended
    }

    private double _drawTimestamp;

    private void Awake()
    {
        Instance = this;
    }

    public override void OnNetworkSpawn()
    {
        if (IsServer)
        {
            NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        if (IsServer && NetworkManager.Singleton.ConnectedClients.Count == 2)
        {
            StartCoroutine(StartDuelSequence());
        }
    }

    public IEnumerator StartDuelSequence()
    {
        currentGameState.Value = GameState.BackToBack;
        yield return new WaitForSeconds(3f);

        currentGameState.Value = GameState.WalkingAway;
        yield return new WaitForSeconds(4f);

        float randomDelay = Random.Range(3f, 6f);
        yield return new WaitForSeconds(randomDelay);

        currentGameState.Value = GameState.ReadyToShoot;
        _drawTimestamp = NetworkManager.Singleton.ServerTime.Time;
        TriggerDrawClientRpc(_drawTimestamp);
    }

    [ClientRpc]
    private void TriggerDrawClientRpc(double drawTime)
    {
        UIManager.Instance.ShowDrawSignal();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void SubmitShotServerRpc(ulong playerId, double shotTimestamp)
    {
        if (currentGameState.Value == GameState.ReadyToShoot)
        {
            currentGameState.Value = GameState.Ended;
            AnnounceWinnerClientRpc(playerId);
        }
        else if (currentGameState.Value == GameState.WalkingAway || currentGameState.Value == GameState.BackToBack)
        {
            currentGameState.Value = GameState.Ended;
            ulong winnerId = (playerId == 0) ? (ulong)1 : 0;
            AnnounceFoulClientRpc(playerId, winnerId);
        }
    }

    [ClientRpc]
    private void AnnounceWinnerClientRpc(ulong winnerId)
    {
        UIManager.Instance.ShowWinner(winnerId);
    }

    [ClientRpc]
    private void AnnounceFoulClientRpc(ulong offenderId, ulong winnerId)
    {
        UIManager.Instance.ShowFoul(offenderId, winnerId);
    }
}