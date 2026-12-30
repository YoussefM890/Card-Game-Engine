namespace Card_Game_Engine.Services.Stats;

/// <summary>
/// v0.62: how often one address may do something in a while, so nobody fills the disk. Only in memory, and gone when the while is over:
/// an address is never written down.
/// </summary>
public sealed class PerAddress(int most, TimeSpan during, TimeProvider clock)
{
    private const int MostAddresses = 5000;
    private readonly Dictionary<string, (int Times, DateTimeOffset Until)> _seen = new();

    public bool Allows(string address)
    {
        lock (_seen)
        {
            var now = clock.GetUtcNow();
            if (_seen.TryGetValue(address, out var before) && before.Until > now)
            {
                if (before.Times >= most) return false;
                _seen[address] = (before.Times + 1, before.Until);
                return true;
            }

            if (_seen.Count >= MostAddresses) foreach (var old in _seen.Where(s => s.Value.Until <= now).Select(s => s.Key).ToList()) _seen.Remove(old);
            if (_seen.Count >= MostAddresses) return false; // (so many at once is no visit any more)
            _seen[address] = (1, now + during);
            return true;
        }
    }
}
