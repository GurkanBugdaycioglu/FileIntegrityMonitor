using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FimCore.Services
{
    public class ExclusionRuleMatcher
    {
        private readonly HashSet<string> _excludedExtensions;
        private readonly HashSet<string> _excludedFolders;

        public ExclusionRuleMatcher(
            IEnumerable<string>? excludedExtensions = null,
            IEnumerable<string>? excludedFolders = null)
        {
            _excludedExtensions = new HashSet<string>(
                (excludedExtensions ?? Enumerable.Empty<string>())
                    .Where(e => !string.IsNullOrWhiteSpace(e))
                    .Select(e => e.Trim().StartsWith('.') ? e.Trim() : "." + e.Trim()),
                StringComparer.OrdinalIgnoreCase);

            _excludedFolders = new HashSet<string>(
                (excludedFolders ?? Enumerable.Empty<string>())
                    .Where(f => !string.IsNullOrWhiteSpace(f))
                    .Select(f => f.Trim().Trim(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                StringComparer.OrdinalIgnoreCase);
        }

        public bool IsExcluded(string filePath, string? rootDirectory = null)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return false;

            string extension = Path.GetExtension(filePath);
            if (!string.IsNullOrEmpty(extension) && _excludedExtensions.Contains(extension))
                return true;

            string pathToCheck = filePath;
            if (!string.IsNullOrWhiteSpace(rootDirectory))
            {
                string fullRoot = Path.GetFullPath(rootDirectory);
                string fullTarget = Path.GetFullPath(filePath);
                if (fullTarget.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                {
                    pathToCheck = Path.GetRelativePath(fullRoot, fullTarget);
                }
            }

            string? directory = Path.GetDirectoryName(pathToCheck);
            if (!string.IsNullOrEmpty(directory))
            {
                string[] segments = directory.Split(
                    new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                    StringSplitOptions.RemoveEmptyEntries);

                foreach (string segment in segments)
                {
                    if (_excludedFolders.Contains(segment))
                        return true;
                }
            }

            return false;
        }
    }
}