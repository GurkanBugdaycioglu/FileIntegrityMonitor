using System.Collections.Generic;
using FimCore.Models;

namespace FimCore.Interfaces
{
    public interface IReportExporter
    {
        void Export(IEnumerable<IntegrityEvent> events, string outputPath);
    }
}