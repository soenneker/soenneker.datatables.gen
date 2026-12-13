using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using static Soenneker.DataTables.Gen.SymbolMetadata;

namespace Soenneker.DataTables.Gen;

internal sealed class ColumnMetadata
{
    internal IPropertySymbol Property { get; }
    internal AttributeData? Column { get; }
    internal TypedConstant Data { get; }
    internal string ExternalName { get; }
    internal string Field { get; }
    internal bool Searchable { get; }
    internal bool Orderable { get; }
    internal int Order { get; } = -1;
    internal List<ColumnMetadata>? StringLeaves { get; private set; }

    private readonly ColumnMetadata? _parent;
    private readonly string _jsonPath;
    private string? _access;
    private string? _guard;

    internal string Access => _access ??= (_parent?.Access ?? "item") + ".@" + Property.Name;
    internal string Guard => _guard ??= _parent == null ? "" : _parent.Guard +
        (_parent.Property.Type.IsReferenceType ? _parent.Access + " != null && " : "");

    internal ColumnMetadata(IPropertySymbol property, ColumnMetadata? parent)
    {
        Property = property;
        _parent = parent;
        _jsonPath = parent == null ? JsonName(property) : parent._jsonPath + "." + JsonName(property);
        Field = Argument(Attribute(property, "Soenneker.Attributes.MapTo.MapToAttribute")) ?? _jsonPath;
        Column = Attribute(property, ColumnAttribute);
        if (Column != null)
        {
            foreach (var argument in Column.NamedArguments)
            {
                switch (argument.Key)
                {
                    case "Data": Data = argument.Value; break;
                    case "Searchable": Searchable = argument.Value.Value is true; break;
                    case "Orderable": Orderable = argument.Value.Value is true; break;
                    case "Order" when argument.Value.Value is int order: Order = order; break;
                }
            }
        }
        else
        {
            Searchable = Attribute(property, SearchableAttribute) != null;
            Orderable = Attribute(property, OrderableAttribute) != null;
            if (parent != null && !Searchable && !Orderable && property.Type.SpecialType == SpecialType.System_String)
            {
                Searchable = parent.Searchable;
                Orderable = parent.Orderable;
            }
        }

        ExternalName = Data.Kind != TypedConstantKind.Array && Data.Value is string name ? name : _jsonPath;
        if (property.Type.SpecialType == SpecialType.System_String)
        {
            for (ColumnMetadata? current = parent; current != null; current = current._parent)
                (current.StringLeaves ??= new List<ColumnMetadata>()).Add(this);
        }
    }
}
