using System.Threading.Tasks;

namespace EmoTracker.Providers.NWA.AddressMaps;

class DefaultAddressMap(string domain = "System Bus") : INwaAddressMap
{
    readonly string _domain = domain;

    public Task InitializeAsync(NwaRawDomainReader readDomain)
    {
        return Task.CompletedTask;
    }

    public NwaAddressMapping? MapAddress(ulong busAddress)
    {
        return new NwaAddressMapping(_domain, busAddress);
    }
}
