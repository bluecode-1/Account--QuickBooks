using System;
using System.Security.Cryptography;
using System.Text;

namespace QuickBooksClone.Licensing
{
    /// <summary>
    /// Derives a stable identifier for the current machine so licenses can
    /// optionally be locked to one computer. Based on the machine name and
    /// OS platform - deterministic across runs, no admin rights needed.
    /// </summary>
    public static class MachineIdProvider
    {
        public static Guid GetMachineId()
        {
            string fingerprint = $"QBClone|{Environment.MachineName.ToUpperInvariant()}|{Environment.OSVersion.Platform}";
            byte[] hash = MD5.HashData(Encoding.UTF8.GetBytes(fingerprint));
            return new Guid(hash);
        }

        public static string GetMachineIdDisplay() => GetMachineId().ToString("D").ToUpperInvariant();
    }
}
