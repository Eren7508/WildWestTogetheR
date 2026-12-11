using Unity.Netcode;

namespace Market.Networking
{
    public interface INetworkTransportConfigurator
    {
        void Apply(NetworkManager networkManager, string address, ushort port);
    }
}
