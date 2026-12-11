using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace Market.Networking
{
    public sealed class UnityTransportConfigurator : MonoBehaviour, INetworkTransportConfigurator
    {
        [SerializeField] private UnityTransport unityTransport;

        public void Apply(NetworkManager networkManager, string address, ushort port)
        {
            if (unityTransport == null)
            {
                unityTransport = networkManager != null ? networkManager.NetworkConfig.NetworkTransport as UnityTransport : null;
            }

            if (unityTransport == null)
            {
                unityTransport = FindAnyObjectByType<UnityTransport>();
            }

            if (unityTransport == null) return;

            unityTransport.ConnectionData.Address = address;
            unityTransport.ConnectionData.Port = port;
            unityTransport.ConnectionData.ServerListenAddress = "0.0.0.0";
        }
    }
}
