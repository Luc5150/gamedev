using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

public static class RelayConnector
{
    private const string ConnectionType = "dtls";

    private static async Task SignIn()
    {
        if (UnityServices.State != ServicesInitializationState.Initialized)
        {
            await UnityServices.InitializeAsync();
        }

        if (!AuthenticationService.Instance.IsSignedIn)
        {
            await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }
    }

    public static async Task<string> PrepareHost(UnityTransport transport, int maxGuests)
    {
        await SignIn();
        Allocation allocation = await RelayService.Instance.CreateAllocationAsync(maxGuests);
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
        return await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);
    }

    public static async Task PrepareJoin(UnityTransport transport, string joinCode)
    {
        await SignIn();
        JoinAllocation allocation = await RelayService.Instance.JoinAllocationAsync(joinCode);
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(allocation, ConnectionType));
    }
}
