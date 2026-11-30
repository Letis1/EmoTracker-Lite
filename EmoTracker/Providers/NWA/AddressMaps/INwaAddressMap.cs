using System.Threading.Tasks;

namespace EmoTracker.Providers.NWA.AddressMaps;

interface INwaAddressMap
{
    Task InitializeAsync(NwaRawDomainReader readDomain);

    NwaAddressMapping? MapAddress(ulong busAddress);
}

struct NwaAddressMapping(string domain, ulong offset)
{
    public string Domain = domain;
    public ulong Offset = offset;
}

delegate Task<byte[]> NwaRawDomainReader(string domain, ulong offset, int length);
