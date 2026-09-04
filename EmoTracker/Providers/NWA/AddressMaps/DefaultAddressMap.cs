using System.Threading.Tasks;

namespace EmoTracker.Providers.NWA.AddressMaps
{
    internal class DefaultAddressMap : INwaAddressMap
    {
        readonly string mDomain;

        public DefaultAddressMap(string domain = "System Bus")
        {
            mDomain = domain;
        }

        public Task InitializeAsync(NwaRawDomainReader readDomain)
        {
            return Task.CompletedTask;
        }

        public NwaAddressMapping? MapAddress(ulong busAddress)
        {
            return new NwaAddressMapping(mDomain, busAddress);
        }
    }
}
