using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Distributed;

namespace JGUZDV.AspNetCore.Authentication.Cookies;

/// <summary>
/// Uses IDistributetCache as TicketStore
/// </summary>
public class DistributedCacheTicketStore : ITicketStore
{
    private readonly string _keyPrefix = nameof(DistributedCacheTicketStore);

    private readonly IDistributedCache _distributedCache;
    private readonly ISecureDataFormat<AuthenticationTicket> _ticketDataFormat;

    /// <summary>
    /// Initializes a new instance of the <see cref="DistributedCacheTicketStore"/> class.
    /// </summary>
    /// <param name="distributedCache">The distributed cache used to store authentication tickets.</param>
    /// <param name="ticketDataFormat">The secure data format used to protect and unprotect authentication tickets.</param>
    public DistributedCacheTicketStore(IDistributedCache distributedCache,
        ISecureDataFormat<AuthenticationTicket> ticketDataFormat)
    {
        _distributedCache = distributedCache;
        _ticketDataFormat = ticketDataFormat;
    }

    /// <summary>
    /// Removes the cached value associated with the specified key.
    /// </summary>
    /// <param name="key">The key of the cached value to remove.</param>
    /// <returns>A task that represents the asynchronous remove operation.</returns>
    public async Task RemoveAsync(string key)
    {
        await _distributedCache.RemoveAsync(key);
    }

    /// <summary>
    /// Renews the authentication ticket in the distributed cache.
    /// </summary>
    /// <param name="key">The key under which the ticket is stored.</param>
    /// <param name="ticket">The authentication ticket to renew.</param>
    /// <returns>A task that represents the asynchronous renewal operation.</returns>
    public async Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        var entryOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpiration = ticket.Properties.ExpiresUtc
        };

        var protectedData = _ticketDataFormat.Protect(ticket);
        await _distributedCache.SetStringAsync(key, protectedData, entryOptions);
    }

    /// <summary>
    /// Retrieves and unprotects an authentication ticket from the distributed cache.
    /// </summary>
    /// <param name="key">The key of the cached authentication ticket.</param>
    /// <returns>The authentication ticket, or <c>null</c> if no value is stored for the key.</returns>
    public async Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        var protectedData = await _distributedCache.GetStringAsync(key);
        if (protectedData == null)
        {
            return null;
        }

        return _ticketDataFormat.Unprotect(protectedData);
    }

    /// <summary>
    /// Stores the authentication ticket using a newly generated key.
    /// </summary>
    /// <param name="ticket">The authentication ticket to store.</param>
    /// <returns>The key assigned to the stored ticket.</returns>
    public async Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        var key = $"{_keyPrefix}:{Guid.NewGuid()}";
        await RenewAsync(key, ticket);

        return key;
    }
}
