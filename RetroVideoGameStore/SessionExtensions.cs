using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace RetroVideoGameStore
{
    public static class SessionExtensions
    {
        // Library to store complex objects in a session variable using JSON
        public static void SetObject<T>(this ISession session, string key, T value)
        {
            session.SetString(key, JsonSerializer.Serialize(value));
        }

        public static T? GetObject<T>(this ISession session, string key)
        {
            var value = session.GetString(key);
            return value == null ? default : JsonSerializer.Deserialize<T>(value);
        }
    }
}