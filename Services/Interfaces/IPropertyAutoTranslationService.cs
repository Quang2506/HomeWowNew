using Core.ViewModels.Admin;
using System.Threading.Tasks;

namespace Services.Interfaces
{
    public interface IPropertyAutoTranslationService
    {
        Task<PropertyAutoTranslateResult> AutoTranslatePropertyAsync(PropertyEditVm vm, bool overwriteExisting = false);
    }

    public class PropertyAutoTranslateResult
    {
        public bool Enabled { get; set; }
        public bool Success { get; set; }
        public bool HasChanges { get; set; }
        public string Message { get; set; }
    }
}