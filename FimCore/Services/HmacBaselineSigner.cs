using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using FimCore.Interfaces;

namespace FimCore.Services
{
    public class HmacBaselineSigner : IBaselineSigner
    {
        private readonly byte[] _secretKey;

        public HmacBaselineSigner(string secretKey)
        {
            if (string.IsNullOrWhiteSpace(secretKey))
                throw new ArgumentException("Gizli anahtar boş olamaz.", nameof(secretKey));

            _secretKey = Encoding.UTF8.GetBytes(secretKey);
        }

        public void SignFile(string filePath)
        {
            if (!File.Exists(filePath))
                throw new FileNotFoundException("İmzalanacak dosya bulunamadı.", filePath);

            byte[] fileBytes = File.ReadAllBytes(filePath);
            byte[] hmacBytes = HMACSHA256.HashData(_secretKey, fileBytes);
            string signatureHex = Convert.ToHexString(hmacBytes);

            File.WriteAllText(GetSignaturePath(filePath), signatureHex, new UTF8Encoding(false));
        }

        public bool VerifyFile(string filePath)
        {
            string sigPath = GetSignaturePath(filePath);

            if (!File.Exists(filePath) || !File.Exists(sigPath))
                return false;

            try
            {
                string storedHex = File.ReadAllText(sigPath, Encoding.UTF8).Trim();
                byte[] storedBytes = Convert.FromHexString(storedHex);

                byte[] fileBytes = File.ReadAllBytes(filePath);
                byte[] computedBytes = HMACSHA256.HashData(_secretKey, fileBytes);

                return CryptographicOperations.FixedTimeEquals(storedBytes, computedBytes);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private static string GetSignaturePath(string filePath) => $"{filePath}.sig";
    }
}