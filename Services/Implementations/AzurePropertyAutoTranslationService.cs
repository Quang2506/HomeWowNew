using Core.ViewModels.Admin;
using Services.Interfaces;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Services.Implementations
{
    public class AzurePropertyAutoTranslationService : IPropertyAutoTranslationService
    {
        private static readonly HttpClient _http = new HttpClient();
        private readonly JavaScriptSerializer _ser = new JavaScriptSerializer();

        private readonly string _subscriptionKey;
        private readonly string _region;
        private readonly string _endpoint;

        public AzurePropertyAutoTranslationService()
        {
            _subscriptionKey = (ConfigurationManager.AppSettings["AzureTranslator.Key"] ?? "").Trim();
            _region = (ConfigurationManager.AppSettings["AzureTranslator.Region"] ?? "").Trim();
            _endpoint = (ConfigurationManager.AppSettings["AzureTranslator.Endpoint"] ?? "https://api.cognitive.microsofttranslator.com").Trim().TrimEnd('/');
        }

        public async Task<PropertyAutoTranslateResult> AutoTranslatePropertyAsync(PropertyEditVm vm, bool overwriteExisting = false)
        {
            if (vm == null)
            {
                return new PropertyAutoTranslateResult
                {
                    Enabled = IsEnabled(),
                    Success = false,
                    HasChanges = false,
                    Message = "View model is null."
                };
            }

            if (!IsEnabled())
            {
                return new PropertyAutoTranslateResult
                {
                    Enabled = false,
                    Success = false,
                    HasChanges = false,
                    Message = "Azure Translator is not configured."
                };
            }

            var sourceFields = new List<ScalarField>
            {
                new ScalarField("Title", ReadNestedString(vm, "Vi", "Title")),
                new ScalarField("Description", ReadNestedString(vm, "Vi", "Description")),
                new ScalarField("AddressLine", ReadNestedString(vm, "Vi", "AddressLine")),
                new ScalarField("Amenities", ReadNestedString(vm, "Vi", "Amenities"))
            };

            var fieldsToTranslate = sourceFields
                .Where(x => !string.IsNullOrWhiteSpace(x.SourceText))
                .Where(x => overwriteExisting || NeedsAnyTarget(vm, x.PropertyName))
                .ToList();

            bool hasChanges = false;

            if (fieldsToTranslate.Count > 0)
            {
                var translatedRows = await TranslateBatchAsync(fieldsToTranslate.Select(x => x.SourceText).ToList());

                for (int i = 0; i < fieldsToTranslate.Count; i++)
                {
                    var field = fieldsToTranslate[i];
                    var translated = translatedRows[i];

                    hasChanges |= TryWriteNestedString(vm, "En", field.PropertyName, translated.En, overwriteExisting);
                    hasChanges |= TryWriteNestedString(vm, "Zh", field.PropertyName, translated.ZhHans, overwriteExisting);
                }
            }

            var viTags = ParseTags(ReadNestedString(vm, "Vi", "InforProperty"));
            if (viTags.Count > 0)
            {
                var shouldTranslateTags = overwriteExisting
                                         || string.IsNullOrWhiteSpace(ReadNestedString(vm, "En", "InforProperty"))
                                         || string.IsNullOrWhiteSpace(ReadNestedString(vm, "Zh", "InforProperty"));

                if (shouldTranslateTags)
                {
                    var translatedTags = await TranslateBatchAsync(viTags);
                    var enTags = string.Join(",", translatedTags.Select(x => CleanupTag(x.En)).Where(x => !string.IsNullOrWhiteSpace(x)));
                    var zhTags = string.Join(",", translatedTags.Select(x => CleanupTag(x.ZhHans)).Where(x => !string.IsNullOrWhiteSpace(x)));

                    hasChanges |= TryWriteNestedString(vm, "En", "InforProperty", enTags, overwriteExisting);
                    hasChanges |= TryWriteNestedString(vm, "Zh", "InforProperty", zhTags, overwriteExisting);
                }
            }

            return new PropertyAutoTranslateResult
            {
                Enabled = true,
                Success = true,
                HasChanges = hasChanges,
                Message = hasChanges ? "EN/ZH fields were updated from Vietnamese." : null
            };
        }

        private bool IsEnabled()
        {
            return !string.IsNullOrWhiteSpace(_subscriptionKey)
                && !string.IsNullOrWhiteSpace(_region)
                && !string.IsNullOrWhiteSpace(_endpoint);
        }

        private bool NeedsAnyTarget(object vm, string propertyName)
        {
            return string.IsNullOrWhiteSpace(ReadNestedString(vm, "En", propertyName))
                || string.IsNullOrWhiteSpace(ReadNestedString(vm, "Zh", propertyName));
        }

        private async Task<List<TranslatedRow>> TranslateBatchAsync(IList<string> inputTexts)
        {
            if (inputTexts == null || inputTexts.Count == 0)
                return new List<TranslatedRow>();

            var body = inputTexts
                .Select(x => new TranslateRequestItem { Text = x ?? string.Empty })
                .ToList();

            var uri = _endpoint + "/translate?api-version=3.0&from=vi&to=en&to=zh-Hans";
            using (var request = new HttpRequestMessage(HttpMethod.Post, uri))
            {
                request.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Key", _subscriptionKey);
                request.Headers.TryAddWithoutValidation("Ocp-Apim-Subscription-Region", _region);
                request.Headers.TryAddWithoutValidation("X-ClientTraceId", Guid.NewGuid().ToString());
                request.Content = new StringContent(_ser.Serialize(body), Encoding.UTF8, "application/json");

                using (var response = await _http.SendAsync(request))
                {
                    var raw = await response.Content.ReadAsStringAsync();
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new Exception("HTTP " + (int)response.StatusCode + ": " + TrimForMessage(raw));
                    }

                    var items = _ser.Deserialize<List<TranslateResponseItem>>(raw) ?? new List<TranslateResponseItem>();
                    if (items.Count != inputTexts.Count)
                    {
                        throw new Exception("Translator returned unexpected item count.");
                    }

                    return items.Select(x => new TranslatedRow
                    {
                        En = x.translations == null
                            ? string.Empty
                            : (x.translations.FirstOrDefault(t => string.Equals(t.to, "en", StringComparison.OrdinalIgnoreCase))?.text ?? string.Empty),
                        ZhHans = x.translations == null
                            ? string.Empty
                            : (x.translations.FirstOrDefault(t => string.Equals(t.to, "zh-Hans", StringComparison.OrdinalIgnoreCase))?.text ?? string.Empty)
                    }).ToList();
                }
            }
        }

        private string ReadNestedString(object obj, string subPropertyName, string childPropertyName)
        {
            if (obj == null)
                return string.Empty;

            var subProp = obj.GetType().GetProperty(subPropertyName);
            if (subProp == null)
                return string.Empty;

            var subObj = subProp.GetValue(obj);
            if (subObj == null)
                return string.Empty;

            var childProp = subObj.GetType().GetProperty(childPropertyName);
            if (childProp == null)
                return string.Empty;

            var value = childProp.GetValue(subObj);
            return (value ?? string.Empty).ToString().Trim();
        }

        private bool TryWriteNestedString(object obj, string subPropertyName, string childPropertyName, string newValue, bool overwriteExisting)
        {
            if (obj == null)
                return false;

            var subProp = obj.GetType().GetProperty(subPropertyName);
            if (subProp == null)
                return false;

            var subObj = subProp.GetValue(obj);
            if (subObj == null)
                return false;

            var childProp = subObj.GetType().GetProperty(childPropertyName);
            if (childProp == null || !childProp.CanWrite)
                return false;

            var currentValue = (childProp.GetValue(subObj) ?? string.Empty).ToString().Trim();
            newValue = (newValue ?? string.Empty).Trim();

            if (string.IsNullOrWhiteSpace(newValue))
                return false;

            if (!overwriteExisting && !string.IsNullOrWhiteSpace(currentValue))
                return false;

            if (string.Equals(currentValue, newValue, StringComparison.Ordinal))
                return false;

            childProp.SetValue(subObj, newValue);
            return true;
        }

        private List<string> ParseTags(string raw)
        {
            return (raw ?? string.Empty)
                .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => (x ?? string.Empty).Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private string CleanupTag(string value)
        {
            value = (value ?? string.Empty).Trim();
            while (value.Contains(",,"))
                value = value.Replace(",,", ",");
            return value.Trim().Trim(',');
        }

        private string TrimForMessage(string raw)
        {
            raw = (raw ?? string.Empty).Trim();
            return raw.Length <= 300 ? raw : raw.Substring(0, 300);
        }

        private sealed class ScalarField
        {
            public ScalarField(string propertyName, string sourceText)
            {
                PropertyName = propertyName;
                SourceText = sourceText;
            }

            public string PropertyName { get; private set; }
            public string SourceText { get; private set; }
        }

        private sealed class TranslatedRow
        {
            public string En { get; set; }
            public string ZhHans { get; set; }
        }

        private sealed class TranslateRequestItem
        {
            public string Text { get; set; }
        }

        private sealed class TranslateResponseItem
        {
            public List<TranslateResponseTranslation> translations { get; set; }
        }

        private sealed class TranslateResponseTranslation
        {
            public string text { get; set; }
            public string to { get; set; }
        }
    }
}