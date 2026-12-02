# SmartSolrSchema

This module enhances the built-in Sitecore Solr Populate Managed Schema functionality by populating not only standard Sitecore dynamic fields but also reads any custom languages that are set up in the Sitecore Master database under `/sitecore/system/languages`.

## Why?

If you add a new language to Sitecore, for example Korean, and start adding items based on that language, when it comes to indexing on Solr you will see issues about missing dynamic fields about the `ko` language.

Example:

> org.apache.solr.common.SolrException: ERROR: [doc=sitecore://master/{bfde3d21-3a67-4938-aa90-33da9caf7bf5}?lang=cs-cz&ver=1] unknown field '__display_name_t_cs' 

Usually you would then need to manually patch the Solr schema yourself [like this](https://sitecore.stackexchange.com/a/2042/1278).

That is a very manual process and makes the DevOps side of things much more tricky. So let's automate it!

### Date *_dtm Bugfix

This module also fixes a Sitecore bug where Solr datetimeCollection has fieldNameFormat="{0}_dtm" but the schema builder format is "*_tdtm"

### Date Sorting

There is a somewhat common issue with sorting by date fields in Solr where it does not always sort correctly. It happens more often if you have a lot of items that you are searching and ordering.
This has been blogged about [here](https://www.sitecorenutsbolts.net/2014/11/06/Sitecore-Sorting-by-Date-with-SOLR/) by Rich Seal, where the fix is to add a date field to the solr managed schema that is `indexed="true" stored="false"`.
I have made this easier for you by automatically adding a `*_tdts` dynamic field with this setting. You can then use it in your project as follows:

1. Open the `App_Config/Modules/SmartSolrSchema/DateTimeSortable.config` and uncomment the example computed field. Update the `fieldName` parameter with your field name.
2. Add as many fields as you need to sort by here.
3. Build and deploy your solution and do a full index rebuild
4. You can now sort by `fieldname_tdts` which will return accurate results.

## Sitecore Version Support

* Sitecore 10.5.x (Solr 10) - Supported - Use the `SmartSolrSchema.SC105` nuget package (version 2.x, current `main`)
* Sitecore 10.1.x to 10.4.x - Use the [SmartSolrSchema.SC101](https://www.nuget.org/packages/SmartSolrSchema.SC101) nuget package (1.x, no longer updated).
  Note: Sitecore 10.4.1 with Solr 9.8 introduced `SortableTextField` types that SC101 does not create; sorting on text fields is affected there too.
* Sitecore 9.1.x to 10.0.x  - Use the [SmartSolrSchema.SC91-100](https://www.nuget.org/packages/SmartSolrSchema.SC91-100) nuget package (no longer updated)
* Sitecore 9.x and earlier  - Not Supported

> **Do not use `SmartSolrSchema.SC101` on Sitecore 10.5.** It loads, but it replaces the whole Sitecore schema with the
> 10.1 one, so the Solr 10 `SortableTextField` types (`text_gen_sort`, `lowercase_sort`) are never created and sorting on
> `_name`, `_displayname`, `_template`, `*_t` and similar fields fails on Solr 10.

### 2.0.0 – Sitecore 10.5

Sitecore 10.5 reworked schema population for Solr 10, so 2.0.0 no longer carries its own copy of the Sitecore schema.
`PopulateSolrSchemaHelper` derives from Sitecore's
`Sitecore.ContentSearch.SolrProvider.Pipelines.PopulateSolrSchema.SchemaPopulateHelper`, which keeps every Sitecore 10.5
schema change (SortableTextField types, language text field type replacement, built-in language fields), and only adds:

* `*_t_{iso}` dynamic fields for languages under `/sitecore/system/languages` that Sitecore does not already cover
  (type `text_{iso}` if it exists in the core, otherwise `text_gen_sort`, the same fallback Sitecore uses),
* the `*_tdts` sortable date dynamic field.

The assembly name, the `SmartSolrSchema.Pipelines.SolrProvider.DefaultPopulateHelperFactory` type and
`PopulateSolrSchema.config` are unchanged. Sitecore 10.5 uses a configured `IPopulateHelperFactory` unless it is
Sitecore's own `DefaultPopulateHelperFactory`. `DateTimeSortable.config` additionally maps the `datetimeEnumerable`
type introduced in 10.5 to `*_tdtm`.

Verified against Solr 10.0.0 with the Sitecore 10.5.0 rev. 014188 assemblies: field types and fields are accepted by the
Solr Schema API (also when re-populating), the resulting schema equals the Sitecore 10.5 default schema plus the fields
above, and sorting works on `_name` and on added language fields.

Earlier versions are available in git history (tags/commits before 2.0.0).

## How to install

1. Install the nuget package.
2. If you're using PackageReferences then you'll also need to copy in the configs in the package `App_Config/Modules/SmartSolrSchema`
3. Build your solution and ensure the `SmartSolrSchema.dll` and configs are deployed

## How to use

1. Log into Sitecore and go to the Control Panel
2. Open the Populate Solr Managed Schema window
3. Check the indexes you want to populate and click Populate
4. Ensure that the process Succeeded. You can also check the logs to see what custom languages have been populated. For example: `SmartSolrSchema: adding custom defined language to schema ko`
5. Close the dialog and open the Indexing Manager
6. Rebuild the indexes
7. You can check the Crawling log file to make sure you're not getting errors about unknown fields.
