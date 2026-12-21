using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Soenneker.DataTables.Attributes.Column;
using Soenneker.DataTables.Attributes.Searchable;
using Soenneker.DataTables.Attributes.Orderable;

namespace Soenneker.DataTables.Gen;

internal static class SymbolMetadata
{
    internal const string ColumnAttribute = "Soenneker.DataTables.Attributes.Column." + nameof(DataTableColumnAttribute);
    internal const string SearchableAttribute = "Soenneker.DataTables.Attributes.Searchable." + nameof(DataTableSearchableAttribute);
    internal const string OrderableAttribute = "Soenneker.DataTables.Attributes.Orderable." + nameof(DataTableOrderableAttribute);
    internal static string TypeName(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
    internal static string Quote(string value) => SymbolDisplay.FormatLiteral(value, true);
    internal static AttributeData? Attribute(ISymbol symbol, string name)
    {
        foreach (AttributeData attribute in symbol.GetAttributes())
            if (attribute.AttributeClass is { } type && name.EndsWith(type.Name, StringComparison.Ordinal) && type.ToDisplayString() == name)
                return attribute;
        return null;
    }

    private static object? NamedArgument(AttributeData? attribute, string name)
    {
        if (attribute != null)
            foreach (var pair in attribute.NamedArguments)
                if (pair.Key == name) return pair.Value.Value;
        return null;
    }

    internal static bool Flag(AttributeData? attribute, string name, bool fallback = false) => NamedArgument(attribute, name) is bool value ? value : fallback;
    internal static string? Text(AttributeData? attribute, string name) => NamedArgument(attribute, name) as string;
    internal static string? Argument(AttributeData? attribute) => attribute?.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as string : null;
    internal static string JsonName(IPropertySymbol property) => Argument(Attribute(property, "System.Text.Json.Serialization.JsonPropertyNameAttribute")) ?? property.Name;

    internal static IEnumerable<IPropertySymbol> Properties(INamedTypeSymbol type)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (INamedTypeSymbol? current = type; current != null; current = current.BaseType)
            foreach (ISymbol member in current.GetMembers())
            {
                if (member is not IPropertySymbol property || !names.Add(property.Name) || property.IsStatic || property.IsIndexer || property.GetMethod?.DeclaredAccessibility != Accessibility.Public)
                    continue;
                AttributeData? ignore = Attribute(property, "System.Text.Json.Serialization.JsonIgnoreAttribute");
                // JsonIgnore defaults to Always (1); Never and conditional ignores still describe serialized columns.
                if (ignore != null && NamedArgument(ignore, "Condition") is null or 1)
                    continue;
                yield return property;
            }
    }

    internal static List<ColumnMetadata> PropertyPaths(INamedTypeSymbol type, bool nested)
    {
        var result = new List<ColumnMetadata>();
        Visit(type, null, nested, new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default), result);
        return result;
    }

    private static void Visit(INamedTypeSymbol type, ColumnMetadata? parent, bool nested, HashSet<ITypeSymbol> ancestors, List<ColumnMetadata> paths)
    {
        if (!ancestors.Add(type)) return;
        foreach (IPropertySymbol property in Properties(type))
        {
            var path = new ColumnMetadata(property, parent);
            paths.Add(path);
            if (nested && property.Type is INamedTypeSymbol child && !child.IsGenericType && child.SpecialType == SpecialType.None &&
                child.TypeKind != TypeKind.Enum && !IsEnumValue(child) && !child.AllInterfaces.Any(i => i.SpecialType == SpecialType.System_Collections_IEnumerable) &&
                !child.ContainingNamespace.ToDisplayString().StartsWith("System", StringComparison.Ordinal))
                Visit(child, path, nested, ancestors, paths);
        }
        ancestors.Remove(type);
    }

    internal static bool IsEnumValue(INamedTypeSymbol type) => type.GetAttributes().Any(a =>
        a.AttributeClass?.MetadataName == "EnumValueAttribute`1" &&
        a.AttributeClass.ContainingNamespace.ToDisplayString() == "Soenneker.Gen.EnumValues" &&
        a.AttributeClass.TypeArguments[0].SpecialType == SpecialType.System_String) ||
        HasStringValueAndFields(type);

    private static bool HasStringValueAndFields(INamedTypeSymbol type)
    {
        foreach (ISymbol member in type.GetMembers("Value"))
        {
            if (member is not IPropertySymbol { Type.SpecialType: SpecialType.System_String }) continue;
            foreach (ISymbol candidate in type.GetMembers())
                if (candidate is IFieldSymbol field && IsEnumField(field, type)) return true;
            break;
        }
        return false;
    }

    private static bool IsEnumField(IFieldSymbol field, INamedTypeSymbol type) =>
        field.IsStatic && field.DeclaredAccessibility == Accessibility.Public && SymbolEqualityComparer.Default.Equals(field.Type, type);

    internal static IFieldSymbol[] EnumValues(INamedTypeSymbol type) => type.GetMembers().OfType<IFieldSymbol>().Where(f => IsEnumField(f, type)).ToArray();
}
