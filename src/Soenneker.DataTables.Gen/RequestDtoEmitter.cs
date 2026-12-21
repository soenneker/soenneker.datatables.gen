using System.Text;

namespace Soenneker.DataTables.Gen;

internal static class RequestDtoEmitter
{
    internal static void Emit(StringBuilder code) => code.Append("""
            private static readonly global::System.Collections.Generic.HashSet<string> _searchable =
                new global::System.Collections.Generic.HashSet<string>(SearchableFields, global::System.StringComparer.OrdinalIgnoreCase);
            private static readonly global::System.Collections.Generic.HashSet<string> _orderable =
                new global::System.Collections.Generic.HashSet<string>(OrderableFields, global::System.StringComparer.OrdinalIgnoreCase);

            /// <summary>Maps a DataTables request to repository options using generated permissions. Opt into unlisted searchable columns for labels displayed inside another column.</summary>
            public static global::Soenneker.Dtos.RequestDataOptions.RequestDataOptions ToRequestDataOptions(
                global::Soenneker.DataTables.Dtos.ServerSideRequest.DataTableServerSideRequest request, bool includeUnlistedSearchableColumns = false)
            {
                if (request == null) throw new global::System.ArgumentNullException(nameof(request));
                var options = new global::Soenneker.Dtos.RequestDataOptions.RequestDataOptions
                {
                    PageSize = global::System.Math.Min(250, global::System.Math.Max(1, request.Length > 0 ? request.Length : 50)),
                    ContinuationToken = request.ContinuationToken,
                    Search = string.IsNullOrWhiteSpace(request.Search?.Value) ? null : request.Search!.Value!.Trim(),
                    SearchFields = new global::System.Collections.Generic.List<string>(),
                    Filters = new global::System.Collections.Generic.List<global::Soenneker.Dtos.Filters.ExactMatch.ExactMatchFilter>(),
                    OrderBy = new global::System.Collections.Generic.List<global::Soenneker.Dtos.Options.OrderBy.OrderByOption>()
                };
                global::System.Collections.Generic.HashSet<string>? selected = null;
                if (options.Search != null && includeUnlistedSearchableColumns)
                    options.SearchFields.AddRange(SearchableFields);
                if (request.Columns == null) return options;
                bool selectFields = options.Search != null && !includeUnlistedSearchableColumns;
                foreach (var column in request.Columns)
                {
                    if (column.Data == null || !column.Searchable) continue;
                    if (!selectFields && column.Search == null) continue;
                    if (!FieldMappings.TryGetValue(column.Data, out string? field) || !_searchable.Contains(field)) continue;
                    if (selectFields)
                    {
                        if (options.SearchFields.Count < 8)
                        {
                            bool duplicate = false;
                            foreach (string existing in options.SearchFields)
                            {
                                if (!string.Equals(existing, field, global::System.StringComparison.OrdinalIgnoreCase)) continue;
                                duplicate = true;
                                break;
                            }
                            if (!duplicate) options.SearchFields.Add(field);
                        }
                        else
                        {
                            selected ??= new global::System.Collections.Generic.HashSet<string>(options.SearchFields, global::System.StringComparer.OrdinalIgnoreCase);
                            if (selected.Add(field)) options.SearchFields.Add(field);
                        }
                    }
                    if (!string.IsNullOrWhiteSpace(column.Search?.Value))
                        options.Filters.Add(new global::Soenneker.Dtos.Filters.ExactMatch.ExactMatchFilter { Field = field, Value = column.Search!.Value!.Trim() });
                }
                if (request.Order == null) return options;
                foreach (var order in request.Order)
                {
                    if (order.Column < 0 || order.Column >= request.Columns.Count) continue;
                    var column = request.Columns[order.Column];
                    if (column.Data == null || !column.Orderable || !FieldMappings.TryGetValue(column.Data, out string? field) || !_orderable.Contains(field)) continue;
                    var direction = string.Equals(order.Dir, "asc", global::System.StringComparison.OrdinalIgnoreCase)
                        ? global::Soenneker.Enums.SortDirections.SortDirection.Asc
                        : string.Equals(order.Dir, "desc", global::System.StringComparison.OrdinalIgnoreCase)
                            ? global::Soenneker.Enums.SortDirections.SortDirection.Desc : null;
                    if (direction != null) options.OrderBy.Add(new global::Soenneker.Dtos.Options.OrderBy.OrderByOption { Field = field, Direction = direction });
                }
                return options;
            }
        """);
}
