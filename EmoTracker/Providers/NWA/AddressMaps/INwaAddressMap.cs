using System.Threading.Tasks;

namespace EmoTracker.Providers.NWA.AddressMaps
{
    internal interface INwaAddressMap
    {
        Task InitializeAsync(NwaRawDomainReader readDomain);

        NwaAddressMapping? MapAddress(ulong busAddress);
    }

    internal struct NwaAddressMapping
    {
        public string Domain;
        public ulong Offset;

        public NwaAddressMapping(string domain, ulong offset)
        {
            Domain = domain;
            Offset = offset;
        }
    }

    internal delegate Task<byte[]> NwaRawDomainReader(string domain, ulong offset, int length);
}
