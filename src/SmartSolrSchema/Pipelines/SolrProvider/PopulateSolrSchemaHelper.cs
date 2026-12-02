using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using Sitecore.Configuration;
using Sitecore.ContentSearch.SolrProvider.Abstractions;
using Sitecore.ContentSearch.SolrProvider.Pipelines.PopulateSolrSchema;
using Sitecore.Diagnostics;
using SolrNet.Schema;

namespace SmartSolrSchema.Pipelines.SolrProvider
{
    /// <summary>
    /// Sitecore 10.5 (Solr 10) schema populate helper.
    /// Builds on Sitecore's own <see cref="SchemaPopulateHelper"/> so all Sitecore 10.5 schema changes
    /// (SortableTextField types, language field type replacement, built-in language fields) are kept, and only adds:
    /// <list type="bullet">
    /// <item><c>*_t_{iso}</c> dynamic fields for languages defined in the master database that Sitecore does not cover.</item>
    /// <item><c>*_tdts</c> sortable date dynamic field (indexed, not stored) used by <c>DateTimeSortable.config</c>.</item>
    /// </list>
    /// </summary>
    public class PopulateSolrSchemaHelper : SchemaPopulateHelper
    {
        // Same fallback Sitecore 10.5 uses for language fields without a language specific field type.
        private const string FallbackLanguageFieldType = "text_gen_sort";
        private const string LanguagesPath = "/sitecore/system/Languages";

        public PopulateSolrSchemaHelper(SolrSchema solrSchema)
            : base(solrSchema)
        {
        }

        protected override IEnumerable<XElement> GetAddFields()
        {
            var fields = base.GetAddFields().Where(field => field != null).ToList();
            var existingNames = new HashSet<string>(
                fields.Select(field => field.Element("name")?.Value).Where(name => !string.IsNullOrEmpty(name)),
                StringComparer.OrdinalIgnoreCase);

            foreach (var field in GetAdditionalFields())
            {
                var name = field?.Element("name")?.Value;
                if (string.IsNullOrEmpty(name) || !existingNames.Add(name))
                {
                    continue;
                }

                fields.Add(field);
                Log.Info($"SmartSolrSchema: adding dynamic field '{name}' ({field.Element("type")?.Value}) to schema", this);
            }

            return fields;
        }

        protected virtual IEnumerable<XElement> GetAdditionalFields()
        {
            // Date field that can be sorted reliably (indexed, not stored).
            yield return CreateField("*_tdts", "pdate", required: false, indexed: true, stored: false, multiValued: false, omitNorms: false, termVectors: false, termPositions: false, termOffsets: false, defaultValue: null, isDynamic: true);

            foreach (var iso in GetDefinedLanguageIsoCodes())
            {
                var fieldType = TypeExists($"text_{iso}") ? $"text_{iso}" : FallbackLanguageFieldType;
                var field = CreateField($"*_t_{iso}", fieldType, required: false, indexed: true, stored: true, multiValued: false, omitNorms: false, termVectors: false, termPositions: false, termOffsets: false, defaultValue: null, isDynamic: true);
                if (field != null)
                {
                    yield return field;
                }
            }
        }

        protected virtual IEnumerable<string> GetDefinedLanguageIsoCodes()
        {
            // Populate Solr Managed Schema runs on CM; master may not exist on other roles.
            var master = Factory.GetDatabase("master", false);
            var languagesRoot = master?.GetItem(LanguagesPath);
            if (languagesRoot == null)
            {
                Log.Warn($"SmartSolrSchema: '{LanguagesPath}' not found in master database. Custom language fields are not added.", this);
                return Enumerable.Empty<string>();
            }

            return languagesRoot.Children
                .Select(language => language["Iso"])
                .Where(iso => !string.IsNullOrWhiteSpace(iso))
                .Select(iso => iso.Trim().ToLowerInvariant())
                .Distinct()
                .ToList();
        }
    }

    /// <summary>
    /// Populate helper factory configured in <c>App_Config/Modules/SmartSolrSchema/PopulateSolrSchema.config</c>.
    /// Sitecore 10.5 <c>PopulateFields</c> uses a configured <see cref="IPopulateHelperFactory"/> unless it is Sitecore's own
    /// <c>DefaultPopulateHelperFactory</c>.
    /// </summary>
    public class DefaultPopulateHelperFactory : IPopulateHelperFactory
    {
        public ISchemaPopulateHelper GetPopulateHelper(SolrSchema solrSchema)
        {
            Assert.ArgumentNotNull(solrSchema, nameof(solrSchema));
            return new PopulateSolrSchemaHelper(solrSchema);
        }
    }
}
