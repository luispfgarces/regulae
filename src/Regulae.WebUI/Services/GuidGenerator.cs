namespace Regulae.WebUI.Services
{
    using System;
    using System.Security.Cryptography;
    using System.Text;

    internal static class GuidGenerator
    {
        public static Guid GenerateFromString(string source)
        {
            ArgumentNullException.ThrowIfNull(source);
            ArgumentException.ThrowIfNullOrWhiteSpace(source);

            var hashedBytes = SHA256.HashData(Encoding.UTF8.GetBytes(source));
            return new Guid(hashedBytes[..16]);
        }
    }
}