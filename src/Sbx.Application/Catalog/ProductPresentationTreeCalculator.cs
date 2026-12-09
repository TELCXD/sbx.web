namespace Sbx.Application.Catalog;

public sealed record CalculatedPresentationNode(
    ProductPresentationNodeDraft Draft,
    decimal FactorBase,
    int Order);

public sealed record ProductPresentationTreeResult(
    IReadOnlyList<CalculatedPresentationNode> Nodes,
    string BaseKey,
    string PrincipalKey,
    decimal BasePrice,
    decimal PrincipalPrice,
    int? BaseId,
    int? PrincipalId);

public static class ProductPresentationTreeCalculator
{
    public static ProductPresentationTreeResult Calculate(
        IReadOnlyList<ProductPresentationNodeDraft> drafts)
    {
        ArgumentNullException.ThrowIfNull(drafts);

        if (drafts.Count == 0)
        {
            throw new ArgumentException(
                "El producto debe tener al menos una presentación.",
                nameof(drafts));
        }

        var byKey = new Dictionary<string, ProductPresentationNodeDraft>(StringComparer.Ordinal);
        foreach (var draft in drafts)
        {
            if (string.IsNullOrWhiteSpace(draft.Key))
            {
                throw new ArgumentException(
                    "Cada presentación debe tener una clave interna.",
                    nameof(drafts));
            }

            if (!byKey.TryAdd(draft.Key, draft))
            {
                throw new ArgumentException(
                    "Hay presentaciones con la misma clave interna.",
                    nameof(drafts));
            }
        }

        ValidateNamesAndPrices(drafts);
        ValidateParents(drafts, byKey);

        var roots = drafts
            .Where(draft => string.IsNullOrWhiteSpace(draft.ParentKey))
            .ToList();
        if (roots.Count != 1)
        {
            throw new ArgumentException(
                "Debe existir exactamente una presentación principal en el primer nivel.",
                nameof(drafts));
        }

        var root = roots[0];
        var children = BuildChildren(drafts, byKey);

        ValidateReachability(root, children, drafts.Count);

        var baseDraft = ResolveBase(drafts, children);
        var rootFactor = CalculateRootFactor(root, baseDraft, byKey);
        if (rootFactor < 1m - 0.000001m)
        {
            throw new ArgumentException(
                "La unidad base debe ser la presentación más pequeña de la jerarquía.",
                nameof(drafts));
        }

        var ordered = Flatten(root, children);
        var factors = new Dictionary<string, decimal>(StringComparer.Ordinal)
        {
            [root.Key] = rootFactor
        };

        foreach (var node in ordered.Skip(1))
        {
            var parent = byKey[node.ParentKey!];
            var quantity = node.QuantityInParent ?? 0m;
            if (quantity <= 0m)
            {
                throw new ArgumentException(
                    $"La cantidad contenida de {node.Name} debe ser mayor que cero.",
                    nameof(drafts));
            }

            var factor = factors[parent.Key] / quantity;
            factor = decimal.Round(factor, 6, MidpointRounding.AwayFromZero);
            if (factor < 1m - 0.000001m)
            {
                throw new ArgumentException(
                    $"La presentación {node.Name} no puede ser más pequeña que la unidad base.",
                    nameof(drafts));
            }

            factors[node.Key] = factor;
        }

        var baseFactor = factors[baseDraft.Key];
        if (Math.Abs(baseFactor - 1m) > 0.000001m)
        {
            throw new ArgumentException(
                "La unidad base debe ser la presentación más pequeña de la jerarquía.",
                nameof(drafts));
        }

        var calculated = ordered
            .Select((draft, index) => new CalculatedPresentationNode(
                draft,
                factors[draft.Key],
                index))
            .ToList();

        var principal = calculated[0];
        return new ProductPresentationTreeResult(
            calculated,
            baseDraft.Key,
            principal.Draft.Key,
            baseDraft.Price,
            principal.Draft.Price,
            baseDraft.Id,
            principal.Draft.Id);
    }

    private static void ValidateNamesAndPrices(
        IReadOnlyList<ProductPresentationNodeDraft> drafts)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var barcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids = new HashSet<int>();

        foreach (var draft in drafts)
        {
            var name = draft.Name?.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException(
                    "Cada presentación debe tener un nombre.",
                    nameof(drafts));
            }

            if (name.Length > 50)
            {
                throw new ArgumentException(
                    $"El nombre de la presentación {name} no puede superar 50 caracteres.",
                    nameof(drafts));
            }

            if (!names.Add(name))
            {
                throw new ArgumentException(
                    $"Ya existe una presentación con el nombre {name}.",
                    nameof(drafts));
            }

            if (draft.Price < 0m)
            {
                throw new ArgumentException(
                    $"El precio de la presentación {name} no puede ser negativo.",
                    nameof(drafts));
            }

            var barcode = draft.Barcode?.Trim();
            if (barcode is { Length: > 50 })
            {
                throw new ArgumentException(
                    $"El código de barras de {name} no puede superar 50 caracteres.",
                    nameof(drafts));
            }

            if (!string.IsNullOrWhiteSpace(barcode) && !barcodes.Add(barcode))
            {
                throw new ArgumentException(
                    $"Ya existe una presentación con el código de barras {barcode}.",
                    nameof(drafts));
            }

            if (draft.InternalCode is { Length: > 50 })
            {
                throw new ArgumentException(
                    $"El código interno de {name} no puede superar 50 caracteres.",
                    nameof(drafts));
            }

            if (draft.Id is int id && !ids.Add(id))
            {
                throw new ArgumentException(
                    "Hay presentaciones repetidas en la jerarquía.",
                    nameof(drafts));
            }
        }
    }

    private static void ValidateParents(
        IReadOnlyList<ProductPresentationNodeDraft> drafts,
        IReadOnlyDictionary<string, ProductPresentationNodeDraft> byKey)
    {
        foreach (var draft in drafts)
        {
            if (string.IsNullOrWhiteSpace(draft.ParentKey))
            {
                continue;
            }

            if (!byKey.ContainsKey(draft.ParentKey))
            {
                throw new ArgumentException(
                    $"La presentación padre de {draft.Name} no existe.",
                    nameof(drafts));
            }

            if (string.Equals(draft.Key, draft.ParentKey, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    $"La presentación {draft.Name} no puede ser hija de sí misma.",
                    nameof(drafts));
            }
        }

        foreach (var draft in drafts)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var current = draft;
            while (!string.IsNullOrWhiteSpace(current.ParentKey))
            {
                if (!visited.Add(current.Key))
                {
                    throw new ArgumentException(
                        "La jerarquía de presentaciones genera un ciclo.",
                        nameof(drafts));
                }

                current = byKey[current.ParentKey];
            }

            if (!visited.Add(current.Key))
            {
                throw new ArgumentException(
                    "La jerarquía de presentaciones genera un ciclo.",
                    nameof(drafts));
            }
        }
    }

    private static Dictionary<string, List<ProductPresentationNodeDraft>> BuildChildren(
        IReadOnlyList<ProductPresentationNodeDraft> drafts,
        IReadOnlyDictionary<string, ProductPresentationNodeDraft> byKey)
    {
        var children = new Dictionary<string, List<ProductPresentationNodeDraft>>(StringComparer.Ordinal);
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < drafts.Count; index++)
        {
            var draft = drafts[index];
            positions[draft.Key] = index;
            if (string.IsNullOrWhiteSpace(draft.ParentKey))
            {
                continue;
            }

            if (!children.TryGetValue(draft.ParentKey, out var list))
            {
                list = [];
                children[draft.ParentKey] = list;
            }

            list.Add(draft);
        }

        foreach (var list in children.Values)
        {
            list.Sort((left, right) =>
            {
                var order = left.Order.CompareTo(right.Order);
                return order != 0
                    ? order
                    : positions[left.Key].CompareTo(positions[right.Key]);
            });
        }

        return children;
    }

    private static void ValidateReachability(
        ProductPresentationNodeDraft root,
        IReadOnlyDictionary<string, List<ProductPresentationNodeDraft>> children,
        int total)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<ProductPresentationNodeDraft>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (!visited.Add(current.Key))
            {
                continue;
            }

            if (children.TryGetValue(current.Key, out var list))
            {
                foreach (var child in list)
                {
                    stack.Push(child);
                }
            }
        }

        if (visited.Count != total)
        {
            throw new ArgumentException(
                "Todas las presentaciones deben depender de la presentación principal.",
                nameof(children));
        }
    }

    private static ProductPresentationNodeDraft ResolveBase(
        IReadOnlyList<ProductPresentationNodeDraft> drafts,
        IReadOnlyDictionary<string, List<ProductPresentationNodeDraft>> children)
    {
        var marked = drafts.Where(draft => draft.EsBase).ToList();
        if (marked.Count > 1)
        {
            throw new ArgumentException(
                "Solo puede existir una unidad base.",
                nameof(drafts));
        }

        ProductPresentationNodeDraft baseDraft;
        if (marked.Count == 1)
        {
            baseDraft = marked[0];
        }
        else
        {
            var leaves = drafts
                .Where(draft => !children.ContainsKey(draft.Key) || children[draft.Key].Count == 0)
                .ToList();
            if (leaves.Count != 1)
            {
                throw new ArgumentException(
                    "Seleccione una unidad base entre las presentaciones sin hijas.",
                    nameof(drafts));
            }

            baseDraft = leaves[0];
        }

        if (children.TryGetValue(baseDraft.Key, out var baseChildren) && baseChildren.Count > 0)
        {
            throw new ArgumentException(
                "La unidad base no puede contener otras presentaciones.",
                nameof(drafts));
        }

        return baseDraft;
    }

    private static decimal CalculateRootFactor(
        ProductPresentationNodeDraft root,
        ProductPresentationNodeDraft baseDraft,
        IReadOnlyDictionary<string, ProductPresentationNodeDraft> byKey)
    {
        var factor = 1m;
        var current = baseDraft;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        while (!string.Equals(current.Key, root.Key, StringComparison.Ordinal))
        {
            if (!visited.Add(current.Key))
            {
                throw new ArgumentException(
                    "La jerarquía de presentaciones genera un ciclo.",
                    nameof(byKey));
            }

            var quantity = current.QuantityInParent ?? 0m;
            if (quantity <= 0m)
            {
                throw new ArgumentException(
                    $"La cantidad contenida de {current.Name} debe ser mayor que cero.",
                    nameof(byKey));
            }

            factor *= quantity;
            current = byKey[current.ParentKey!];
        }

        return factor;
    }

    private static List<ProductPresentationNodeDraft> Flatten(
        ProductPresentationNodeDraft root,
        IReadOnlyDictionary<string, List<ProductPresentationNodeDraft>> children)
    {
        var result = new List<ProductPresentationNodeDraft>();
        var stack = new Stack<ProductPresentationNodeDraft>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            result.Add(current);
            if (!children.TryGetValue(current.Key, out var list))
            {
                continue;
            }

            for (var index = list.Count - 1; index >= 0; index--)
            {
                stack.Push(list[index]);
            }
        }

        return result;
    }
}
