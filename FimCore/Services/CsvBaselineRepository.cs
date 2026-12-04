using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using FimCore.Interfaces;
using FimCore.Models;
using FimCore.Exceptions;

namespace FimCore.Services
{
    public class CsvBaselineRepository : IBaselineRepository
    {
        private readonly string _csvFilePath;
        private readonly IBaselineSigner _signer;
        public CsvBaselineRepository(string filePath, IBaselineSigner signer)
        {
            _csvFilePath = filePath;
            _signer = signer;
        }
        public List<BaselineEntry> LoadAll()
        {
            if (!File.Exists(_csvFilePath))
                return new List<BaselineEntry>();

            if (!_signer.VerifyFile(_csvFilePath))
            {
                throw new BaselineTamperedException(
                    "KRİTİK GÜVENLİK UYARISI: baselines.csv dosyası veya imzası (.sig) dışarıdan değiştirilmiş! Verilere güvenilemez.");
            }

            var entries = new List<BaselineEntry>();
            var lines = File.ReadAllLines(_csvFilePath, Encoding.UTF8);

            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;

                int lastComma = lines[i].LastIndexOf(',');
                int secondLastComma = lines[i].LastIndexOf(',', lastComma - 1);

                string path = lines[i].Substring(0, secondLastComma).Trim('"');
                string hash = lines[i].Substring(secondLastComma + 1, lastComma - secondLastComma - 1);
                DateTime updated = DateTime.Parse(lines[i].Substring(lastComma + 1));

                entries.Add(new BaselineEntry
                {
                    FilePath = path,
                    Sha256Hash = hash,
                    LastUpdated = updated
                });
            }

            return entries;
        }
        public void SaveAll(List<BaselineEntry> entries)
        {
            var lines = new List<string> { "FilePath,Sha256Hash,LastUpdated" };

            foreach (var entry in entries)
            {
                lines.Add($"{entry.FilePath},{entry.Sha256Hash},{entry.LastUpdated:O}");
            }

            File.WriteAllLines(_csvFilePath, lines, new UTF8Encoding(false));

            _signer.SignFile(_csvFilePath);
        }
    }
}