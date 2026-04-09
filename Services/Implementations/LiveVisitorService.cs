using System;
using System.Linq;
using System.Runtime.Caching;
using System.Web;

namespace Services.Implementations
{
    public static class LiveVisitorService
    {
        private static readonly ObjectCache Cache = MemoryCache.Default;
        private static readonly object _displayLock = new object();
        private static readonly Random _rand = new Random();

        private const string Prefix = "hn_live_visitor_";
        private const string DisplayCountKey = "hn_live_display_count";
        private const int ActiveMinutes = 1;
        private const int DisplayRefreshMinutes = 1;

        public static void Touch(HttpContextBase context)
        {
            if (context == null) return;

            string keyId = null;

            try
            {
                if (context.Session != null)
                {
                    keyId = context.Session.SessionID;
                }
            }
            catch
            {
                // ignore
            }

            if (string.IsNullOrWhiteSpace(keyId))
            {
                keyId = context.Request.UserHostAddress ?? Guid.NewGuid().ToString("N");
            }

            var key = Prefix + keyId;

            Cache.Set(
                key,
                DateTime.UtcNow,
                new CacheItemPolicy
                {
                    AbsoluteExpiration = DateTimeOffset.UtcNow.AddMinutes(ActiveMinutes)
                });
        }

        public static int GetRealOnlineCount()
        {
            return Cache.Count(x => x.Key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase));
        }

        public static int GetFakeDisplayCount()
        {
            var cached = Cache.Get(DisplayCountKey);
            if (cached is int displayCount)
            {
                return displayCount;
            }

            lock (_displayLock)
            {
                cached = Cache.Get(DisplayCountKey);
                if (cached is int cachedDisplayCount)
                {
                    return cachedDisplayCount;
                }

                var real = GetRealOnlineCount();
                var fakeOffset = _rand.Next(30, 61);
                var finalDisplayCount = real + fakeOffset;

                Cache.Set(
                    DisplayCountKey,
                    finalDisplayCount,
                    new CacheItemPolicy
                    {
                        AbsoluteExpiration = DateTimeOffset.UtcNow.AddMinutes(DisplayRefreshMinutes)
                    });

                return finalDisplayCount;
            }
        }
    }
}