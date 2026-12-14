using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public interface IProductSaveUseCase
{
    Task<int> CreateAsync(
        ProductWriteRequest request,
        ProductStockMovement? movement,
        int idTienda,
        CancellationToken cancellationToken,
        IReadOnlyList<ProductPresentationNodeDraft>? presentations = null,
        ProductInitialStockDraft? initialStock = null,
        IReadOnlyList<ProductPackageComponentDraft>? packageComponents = null);

    Task UpdateAsync(
        int id,
        ProductWriteRequest request,
        ProductStockMovement? movement,
        int idTienda,
        CancellationToken cancellationToken,
        IReadOnlyList<ProductPresentationNodeDraft>? presentations = null,
        ProductInitialStockDraft? initialStock = null,
        decimal? principalPrice = null,
        IReadOnlyList<ProductPackageComponentDraft>? packageComponents = null);
}

public sealed class ProductSaveHandler(
    IDbSession session,
    ICurrentUser currentUser,
    IClock clock,
    IProductCommands productCommands,
    IProductRepository productRepository,
    IProductPresentationRepository presentationRepository,
    IInventoryMovementUseCase inventoryMovement,
    IStockRepository stockRepository,
    IProductPackageRepository? packageRepository = null) : IProductSaveUseCase
{
    public async Task<int> CreateAsync(
        ProductWriteRequest request,
        ProductStockMovement? movement,
        int idTienda,
        CancellationToken cancellationToken,
        IReadOnlyList<ProductPresentationNodeDraft>? presentations = null,
        ProductInitialStockDraft? initialStock = null,
        IReadOnlyList<ProductPackageComponentDraft>? packageComponents = null)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        Validate(request, movement, idTienda);

        var isPackage = IsPackage(request);
        ProductPresentationTreeResult? tree = null;
        IReadOnlyList<ProductPackageComponentRequest>? normalizedComponents = null;
        decimal packageCost = 0m;

        if (isPackage)
        {
            (normalizedComponents, packageCost) = await NormalizePackageComponentsAsync(
                null,
                packageComponents,
                cancellationToken);
            request = request with
            {
                BaseCost = packageCost,
                IsInventoryTracked = true,
                SaleType = "UNIDAD"
            };
        }
        else if (presentations is { Count: > 0 })
        {
            tree = ProductPresentationTreeCalculator.Calculate(presentations);
            request = request with { BasePrice = tree.BasePrice };
        }

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await EnsureBarcodesAvailableAsync(
            TenantScope.GetTenantId(currentUser),
            null,
            request,
            tree,
            cancellationToken);

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var id = await productCommands.CreateAsync(ToCreate(request), cancellationToken);
            var now = await clock.NowAsync(cancellationToken);
            var tenantId = TenantScope.GetTenantId(currentUser);
            await presentationRepository.EnsureBaseAsync(
                tenantId,
                id,
                GetUserId(),
                now,
                cancellationToken);

            if (isPackage)
            {
                await presentationRepository.DeactivateNonBaseAsync(
                    tenantId,
                    id,
                    GetUserId(),
                    now,
                    cancellationToken);
                await presentationRepository.UpdateBaseAsync(
                    tenantId,
                    id,
                    await ResolvePackageBaseNameAsync(tenantId, id, cancellationToken),
                    request.BasePrice,
                    request.Barcode,
                    permiteCantidadDecimal: false,
                    GetUserId(),
                    now,
                    cancellationToken);
                await packageRepository!.ReplaceComponentsAsync(
                    tenantId,
                    id,
                    normalizedComponents!,
                    GetUserId(),
                    now,
                    cancellationToken);
            }
            else if (tree is not null)
            {
                await CreatePresentationTreeAsync(
                    tenantId,
                    id,
                    idTienda,
                    tree,
                    initialStock,
                    request.BaseCost,
                    string.Equals(request.SaleType, "PESO", StringComparison.OrdinalIgnoreCase),
                    now,
                    cancellationToken);
            }

            await presentationRepository.EnsurePrincipalAsync(
                tenantId,
                id,
                GetUserId(),
                now,
                cancellationToken);

            if (!isPackage)
            {
                await ApplyMovementAsync(id, request.BaseCost, movement, idTienda, cancellationToken);
            }

            await session.CommitAsync(cancellationToken);
            return id;
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task UpdateAsync(
        int id,
        ProductWriteRequest request,
        ProductStockMovement? movement,
        int idTienda,
        CancellationToken cancellationToken,
        IReadOnlyList<ProductPresentationNodeDraft>? presentations = null,
        ProductInitialStockDraft? initialStock = null,
        decimal? principalPrice = null,
        IReadOnlyList<ProductPackageComponentDraft>? packageComponents = null)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        Validate(request, movement, idTienda);

        if (principalPrice is < 0m)
        {
            throw new ArgumentException("El precio principal es inválido.", nameof(principalPrice));
        }

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        var isPackage = IsPackage(request);
        ProductPresentationTreeResult? tree = null;
        IReadOnlyList<ProductPackageComponentRequest>? normalizedComponents = null;
        decimal packageCost = 0m;

        if (isPackage)
        {
            (normalizedComponents, packageCost) = await NormalizePackageComponentsAsync(
                id,
                packageComponents,
                cancellationToken);
            request = request with
            {
                BaseCost = packageCost,
                IsInventoryTracked = true,
                SaleType = "UNIDAD"
            };
        }
        else if (presentations is { Count: > 0 })
        {
            tree = ProductPresentationTreeCalculator.Calculate(presentations);
            request = request with { BasePrice = tree.BasePrice };
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenantId = TenantScope.GetTenantId(currentUser);
            var now = await clock.NowAsync(cancellationToken);
            ProductPresentationDto? legacyPrincipal = null;

            await EnsureBarcodesAvailableAsync(
                tenantId,
                id,
                request,
                tree,
                cancellationToken);

            if (!isPackage && presentations is not { Count: > 0 } && principalPrice is not null)
            {
                var currentPresentations = await presentationRepository.GetByProductAsync(
                    tenantId,
                    id,
                    includeInactive: false,
                    cancellationToken);
                legacyPrincipal = currentPresentations.FirstOrDefault(presentation => presentation.EsPrincipal)
                    ?? currentPresentations
                        .OrderByDescending(presentation => presentation.FactorBase)
                        .ThenByDescending(presentation => presentation.EsBase)
                        .ThenByDescending(presentation => presentation.Orden)
                        .ThenByDescending(presentation => presentation.Id)
                        .FirstOrDefault();

                if (legacyPrincipal is { EsBase: true })
                {
                    request = request with { BasePrice = principalPrice.Value };
                }
            }

            await productCommands.UpdateAsync(id, ToUpdate(request), cancellationToken);

            if (isPackage)
            {
                await presentationRepository.DeactivateNonBaseAsync(
                    tenantId,
                    id,
                    GetUserId(),
                    now,
                    cancellationToken);
                await presentationRepository.EnsureBaseAsync(
                    tenantId,
                    id,
                    GetUserId(),
                    now,
                    cancellationToken);
                await presentationRepository.UpdateBaseAsync(
                    tenantId,
                    id,
                    await ResolvePackageBaseNameAsync(tenantId, id, cancellationToken),
                    request.BasePrice,
                    request.Barcode,
                    permiteCantidadDecimal: false,
                    GetUserId(),
                    now,
                    cancellationToken);
                await packageRepository!.ReplaceComponentsAsync(
                    tenantId,
                    id,
                    normalizedComponents!,
                    GetUserId(),
                    now,
                    cancellationToken);
                await presentationRepository.EnsurePrincipalAsync(
                    tenantId,
                    id,
                    GetUserId(),
                    now,
                    cancellationToken);
            }
            else
            {
                if (packageRepository is not null)
                {
                    await packageRepository.DeleteComponentsAsync(tenantId, id, cancellationToken);
                }

                if (tree is not null)
                {
                    await SyncPresentationTreeAsync(
                        tenantId,
                        id,
                        tree,
                        string.Equals(request.SaleType, "PESO", StringComparison.OrdinalIgnoreCase),
                        now,
                        cancellationToken);
                }
                else
                {
                    await presentationRepository.EnsureBaseAsync(
                        tenantId,
                        id,
                        GetUserId(),
                        now,
                        cancellationToken);
                    await presentationRepository.EnsurePrincipalAsync(
                        tenantId,
                        id,
                        GetUserId(),
                        now,
                        cancellationToken);

                    if (legacyPrincipal is { EsBase: false } && principalPrice is decimal price)
                    {
                        await presentationRepository.UpdatePriceAsync(
                            tenantId,
                            legacyPrincipal.Id,
                            price,
                            GetUserId(),
                            now,
                            cancellationToken);
                    }
                }

                await ApplyMovementAsync(id, request.BaseCost, movement, idTienda, cancellationToken);
            }

            await session.CommitAsync(cancellationToken);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static bool IsPackage(ProductWriteRequest request)
        => string.Equals(
            request.TipoProducto,
            ProductTypes.Paquete,
            StringComparison.OrdinalIgnoreCase);

    private async Task<string> ResolvePackageBaseNameAsync(
        int tenantId,
        int idProducto,
        CancellationToken cancellationToken)
    {
        var presentations = await presentationRepository.GetByProductAsync(
            tenantId,
            idProducto,
            includeInactive: true,
            cancellationToken);
        var used = presentations
            .Where(presentation => !presentation.EsBase)
            .Select(presentation => presentation.Nombre.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!used.Contains("Paquete"))
        {
            return "Paquete";
        }

        var index = 2;
        while (used.Contains($"Paquete {index}"))
        {
            index++;
        }

        return $"Paquete {index}";
    }

    private async Task<(IReadOnlyList<ProductPackageComponentRequest> Components, decimal Cost)>
        NormalizePackageComponentsAsync(
            int? packageId,
            IReadOnlyList<ProductPackageComponentDraft>? drafts,
            CancellationToken cancellationToken)
    {
        if (packageRepository is null)
        {
            throw new InvalidOperationException("No está configurado el repositorio de paquetes.");
        }

        if (drafts is null || drafts.Count == 0)
        {
            throw new ArgumentException(
                "El paquete debe tener al menos un componente.",
                nameof(drafts));
        }

        if (drafts.Any(draft => draft.Cantidad <= 0m))
        {
            throw new ArgumentException(
                "La cantidad de cada componente debe ser mayor que cero.",
                nameof(drafts));
        }

        if (drafts
            .GroupBy(draft => (draft.IdProducto, draft.IdPresentacion))
            .Any(group => group.Count() > 1))
        {
            throw new ArgumentException(
                "No se puede repetir el mismo producto y presentación en el paquete.",
                nameof(drafts));
        }

        var ids = drafts.Select(draft => draft.IdProducto).Distinct().ToArray();
        if (packageId is int currentId && ids.Contains(currentId))
        {
            throw new ArgumentException(
                "El paquete no puede contenerse a sí mismo.",
                nameof(drafts));
        }

        var tenantId = TenantScope.GetTenantId(currentUser);
        var products = (await productRepository.GetByIdsAsync(ids, cancellationToken))
            .ToDictionary(product => product.Id);
        if (products.Count != ids.Length)
        {
            throw new ArgumentException(
                "Uno o más componentes no existen o están inactivos.",
                nameof(drafts));
        }

        var components = new List<ProductPackageComponentRequest>();
        var cost = 0m;

        for (var index = 0; index < drafts.Count; index++)
        {
            var draft = drafts[index];
            var product = products[draft.IdProducto];

            if (string.Equals(
                    product.TipoProducto,
                    ProductTypes.Paquete,
                    StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    $"El componente {product.Name} no puede ser un paquete.",
                    nameof(drafts));
            }

            if (!product.IsInventoryTracked)
            {
                throw new ArgumentException(
                    $"El componente {product.Name} debe ser inventariable.",
                    nameof(drafts));
            }

            var factor = 1m;
            string? presentationName = null;

            if (draft.IdPresentacion is int presentationId)
            {
                var presentation = await presentationRepository.GetByIdAsync(
                    tenantId,
                    presentationId,
                    cancellationToken);
                if (presentation is null
                    || presentation.IdProducto != product.Id
                    || !presentation.Activo)
                {
                    throw new ArgumentException(
                        $"La presentación del componente {product.Name} no es válida.",
                        nameof(drafts));
                }

                factor = presentation.FactorBase;
                presentationName = presentation.Nombre;
            }

            if (factor <= 0m)
            {
                throw new ArgumentException(
                    $"El factor de la presentación del componente {product.Name} es inválido.",
                    nameof(drafts));
            }

            var baseQuantity = decimal.Round(
                draft.Cantidad * factor,
                4,
                MidpointRounding.AwayFromZero);
            cost += decimal.Round(
                product.BaseCost * baseQuantity,
                4,
                MidpointRounding.AwayFromZero);

            components.Add(new ProductPackageComponentRequest(
                product.Id,
                draft.IdPresentacion,
                presentationName,
                factor,
                draft.Cantidad,
                baseQuantity,
                index));
        }

        return (components, decimal.Round(cost, 4, MidpointRounding.AwayFromZero));
    }

    private async Task CreatePresentationTreeAsync(
        int tenantId,
        int idProducto,
        int idTienda,
        ProductPresentationTreeResult tree,
        ProductInitialStockDraft? initialStock,
        decimal baseCost,
        bool allowDecimalQuantities,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var tempBase = await presentationRepository.GetBaseAsync(
            tenantId,
            idProducto,
            cancellationToken)
            ?? throw new InvalidOperationException("No se pudo preparar la unidad base del producto.");

        // La fila base temporal se crea con el nombre de la unidad de medida.
        // Se renombra antes de crear el resto del árbol para liberar ese nombre
        // y evitar conflictos con el índice único de nombres.
        var baseNode = tree.Nodes.First(node =>
            string.Equals(node.Draft.Key, tree.BaseKey, StringComparison.Ordinal));
        var baseDraft = baseNode.Draft;
        var renameBase = await presentationRepository.UpdateAsync(
            tenantId,
            tempBase.Id,
            new ProductPresentationWriteRequest(
                idProducto,
                null,
                baseDraft.Name.Trim(),
                1m,
                baseDraft.Price,
                string.IsNullOrWhiteSpace(baseDraft.Barcode) ? null : baseDraft.Barcode.Trim(),
                baseDraft.AllowsDecimal || allowDecimalQuantities,
                true,
                baseNode.Order,
                null,
                string.IsNullOrWhiteSpace(baseDraft.InternalCode) ? null : baseDraft.InternalCode.Trim(),
                baseDraft.PromotionalPrice,
                baseDraft.PromotionStart,
                baseDraft.PromotionEnd,
                EsPrincipal: false),
            GetUserId(),
            now,
            cancellationToken);
        if (!renameBase)
        {
            throw new InvalidOperationException("No se pudo preparar la unidad base del producto.");
        }

        var created = new Dictionary<string, ProductPresentationDto>(StringComparer.Ordinal);

        foreach (var node in tree.Nodes)
        {
            var draft = node.Draft;
            var isBase = string.Equals(draft.Key, tree.BaseKey, StringComparison.Ordinal);
            int? parentId = draft.ParentKey is null
                ? null
                : created[draft.ParentKey].Id;
            var request = new ProductPresentationWriteRequest(
                idProducto,
                parentId,
                draft.Name.Trim(),
                node.FactorBase,
                draft.Price,
                string.IsNullOrWhiteSpace(draft.Barcode) ? null : draft.Barcode.Trim(),
                draft.AllowsDecimal || allowDecimalQuantities,
                true,
                node.Order,
                draft.ParentKey is null ? null : draft.QuantityInParent,
                string.IsNullOrWhiteSpace(draft.InternalCode) ? null : draft.InternalCode.Trim(),
                draft.PromotionalPrice,
                draft.PromotionStart,
                draft.PromotionEnd,
                EsPrincipal: false);

            ProductPresentationDto presentation;
            if (isBase)
            {
                var updated = await presentationRepository.UpdateAsync(
                    tenantId,
                    tempBase.Id,
                    request,
                    GetUserId(),
                    now,
                    cancellationToken);
                if (!updated)
                {
                    throw new InvalidOperationException("No se pudo actualizar la unidad base.");
                }

                presentation = await presentationRepository.GetByIdAsync(
                    tenantId,
                    tempBase.Id,
                    cancellationToken)
                    ?? throw new InvalidOperationException("No se pudo obtener la unidad base.");
            }
            else
            {
                var newId = await presentationRepository.CreateAsync(
                    tenantId,
                    request,
                    GetUserId(),
                    now,
                    cancellationToken);
                presentation = await presentationRepository.GetByIdAsync(
                    tenantId,
                    newId,
                    cancellationToken)
                    ?? throw new InvalidOperationException("No se pudo crear una presentación.");
            }

            created[draft.Key] = presentation;
        }

        await presentationRepository.ClearPrincipalExceptAsync(
            tenantId,
            idProducto,
            null,
            GetUserId(),
            now,
            cancellationToken);
        await presentationRepository.SetPrincipalAsync(
            tenantId,
            created[tree.PrincipalKey].Id,
            GetUserId(),
            now,
            cancellationToken);

        if (initialStock is null || initialStock.Quantity <= 0m)
        {
            return;
        }

        var index = initialStock.PresentationIndex >= 0
                    && initialStock.PresentationIndex < tree.Nodes.Count
            ? initialStock.PresentationIndex
            : 0;
        var selectedNode = tree.Nodes[index];
        var selected = created[selectedNode.Draft.Key];
        var baseQuantity = decimal.Round(
            initialStock.Quantity * selected.FactorBase,
            4,
            MidpointRounding.AwayFromZero);
        var idTipoEntrada = await stockRepository.GetEntryTypeIdAsync(
            "Ajuste positivo",
            cancellationToken);

        var line = new StockReceiptLine(
            idProducto,
            string.IsNullOrWhiteSpace(initialStock.Lot) ? "SIN-LOTE" : initialStock.Lot.Trim(),
            initialStock.Expiration ?? StockReceiptLine.NoExpiration,
            baseQuantity,
            baseCost,
            0,
            0,
            selected.Id,
            selected.Nombre,
            selected.FactorBase,
            baseQuantity,
            initialStock.Quantity);

        await stockRepository.CreateReceiptAsync(
            new StockReceiptHeader(
                idTienda,
                idTipoEntrada,
                null,
                null,
                null,
                "Stock inicial del producto",
                GetUserId(),
                [line]),
            cancellationToken);
    }

    private async Task SyncPresentationTreeAsync(
        int tenantId,
        int idProducto,
        ProductPresentationTreeResult tree,
        bool allowDecimalQuantities,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var existingBase = await presentationRepository.GetBaseAsync(
            tenantId,
            idProducto,
            cancellationToken);
        var hadExistingBase = existingBase is not null;
        if (existingBase is null)
        {
            await presentationRepository.EnsureBaseAsync(
                tenantId,
                idProducto,
                GetUserId(),
                now,
                cancellationToken);
            existingBase = await presentationRepository.GetBaseAsync(
                tenantId,
                idProducto,
                cancellationToken)
                ?? throw new InvalidOperationException("No se pudo preparar la unidad base del producto.");
        }

        if (hadExistingBase
            && tree.BaseId is int baseId
            && baseId != existingBase.Id)
        {
            throw new InvalidOperationException(
                "La unidad base no se puede cambiar en un producto existente.");
        }

        var existing = (await presentationRepository.GetByProductAsync(
            tenantId,
            idProducto,
            includeInactive: true,
            cancellationToken)).ToList();
        var existingById = existing
            .Where(presentation => presentation.Id != existingBase.Id)
            .ToDictionary(presentation => presentation.Id);
        var inactiveByName = existing
            .Where(presentation => !presentation.EsBase && !presentation.Activo)
            .GroupBy(presentation => presentation.Nombre.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.First(),
                StringComparer.OrdinalIgnoreCase);
        var usedIds = new HashSet<int>();
        var created = new Dictionary<string, ProductPresentationDto>(StringComparer.Ordinal);

        foreach (var node in tree.Nodes)
        {
            var draft = node.Draft;
            var isBase = string.Equals(draft.Key, tree.BaseKey, StringComparison.Ordinal);
            int? parentId = draft.ParentKey is null
                ? null
                : created[draft.ParentKey].Id;

            int? targetId = null;
            if (isBase)
            {
                targetId = existingBase.Id;
            }
            else if (draft.Id is int draftId && existingById.ContainsKey(draftId))
            {
                targetId = draftId;
            }
            else
            {
                var name = draft.Name.Trim();
                if (inactiveByName.TryGetValue(name, out var inactive)
                    && !usedIds.Contains(inactive.Id))
                {
                    targetId = inactive.Id;
                }
            }

            var request = new ProductPresentationWriteRequest(
                idProducto,
                parentId,
                draft.Name.Trim(),
                node.FactorBase,
                draft.Price,
                string.IsNullOrWhiteSpace(draft.Barcode) ? null : draft.Barcode.Trim(),
                draft.AllowsDecimal || allowDecimalQuantities,
                true,
                node.Order,
                draft.ParentKey is null ? null : draft.QuantityInParent,
                string.IsNullOrWhiteSpace(draft.InternalCode) ? null : draft.InternalCode.Trim(),
                draft.PromotionalPrice,
                draft.PromotionStart,
                draft.PromotionEnd,
                EsPrincipal: false);

            ProductPresentationDto presentation;
            if (targetId is int id)
            {
                var updated = await presentationRepository.UpdateAsync(
                    tenantId,
                    id,
                    request,
                    GetUserId(),
                    now,
                    cancellationToken);
                if (!updated)
                {
                    throw new InvalidOperationException(
                        $"No se pudo actualizar la presentación {draft.Name}.");
                }

                presentation = await presentationRepository.GetByIdAsync(
                    tenantId,
                    id,
                    cancellationToken)
                    ?? throw new InvalidOperationException(
                        $"No se pudo obtener la presentación {draft.Name}.");
                usedIds.Add(id);
            }
            else
            {
                var newId = await presentationRepository.CreateAsync(
                    tenantId,
                    request,
                    GetUserId(),
                    now,
                    cancellationToken);
                presentation = await presentationRepository.GetByIdAsync(
                    tenantId,
                    newId,
                    cancellationToken)
                    ?? throw new InvalidOperationException(
                        $"No se pudo crear la presentación {draft.Name}.");
                usedIds.Add(newId);
            }

            created[draft.Key] = presentation;
        }

        foreach (var stale in existing.Where(presentation =>
                     presentation.Activo
                     && !presentation.EsBase
                     && !usedIds.Contains(presentation.Id)))
        {
            await presentationRepository.UpdateAsync(
                tenantId,
                stale.Id,
                new ProductPresentationWriteRequest(
                    idProducto,
                    stale.IdPresentacionPadre,
                    stale.Nombre,
                    stale.FactorBase,
                    stale.PrecioVenta,
                    stale.CodigoBarras,
                    stale.PermiteCantidadDecimal,
                    Activo: false,
                    stale.Orden,
                    stale.CantidadEnPadre,
                    stale.CodigoInterno,
                    stale.PrecioPromocional,
                    stale.PromocionInicio,
                    stale.PromocionFin,
                    EsPrincipal: false),
                GetUserId(),
                now,
                cancellationToken);
        }

        await presentationRepository.ClearPrincipalExceptAsync(
            tenantId,
            idProducto,
            null,
            GetUserId(),
            now,
            cancellationToken);
        await presentationRepository.SetPrincipalAsync(
            tenantId,
            created[tree.PrincipalKey].Id,
            GetUserId(),
            now,
            cancellationToken);
    }

    private async Task ApplyMovementAsync(
        int idProducto,
        decimal costoUnitario,
        ProductStockMovement? movement,
        int idTienda,
        CancellationToken cancellationToken)
    {
        if (movement is null || movement.Cantidad <= 0)
        {
            return;
        }

        var tenantId = TenantScope.GetTenantId(currentUser);
        ProductPresentationDto? presentation = null;
        if (movement.IdPresentacion is int presentationId)
        {
            presentation = await presentationRepository.GetByIdAsync(
                tenantId,
                presentationId,
                cancellationToken);
        }
        else
        {
            var presentations = await presentationRepository.GetByProductAsync(
                tenantId,
                idProducto,
                includeInactive: false,
                cancellationToken);
            presentation = presentations.FirstOrDefault(item => item.EsPrincipal)
                ?? presentations
                    .OrderByDescending(item => item.FactorBase)
                    .ThenByDescending(item => item.EsBase)
                    .ThenByDescending(item => item.Orden)
                    .ThenByDescending(item => item.Id)
                    .FirstOrDefault();
        }

        var factor = presentation?.FactorBase ?? 1m;
        var presentationCost = presentation is null
            ? costoUnitario
            : decimal.Round(costoUnitario * factor, 4, MidpointRounding.AwayFromZero);

        await inventoryMovement.ExecuteInTransactionAsync(
            new StockMovementRequest(
                idTienda,
                idProducto,
                movement.Tipo,
                movement.Cantidad,
                presentationCost,
                "Movimiento registrado desde producto.",
                IdPresentacion: presentation?.Id,
                Lot: movement.Lot,
                Expiration: movement.Expiration),
            cancellationToken);
    }

    private static void Validate(
        ProductWriteRequest request,
        ProductStockMovement? movement,
        int idTienda)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (idTienda <= 0)
        {
            throw new ArgumentException("La tienda es inválida.", nameof(idTienda));
        }

        if (movement is not null && movement.Cantidad < 0)
        {
            throw new ArgumentException("La cantidad del movimiento es inválida.", nameof(movement));
        }
    }

    private static CreateProductRequest ToCreate(ProductWriteRequest request)
        => new(
            request.Sku,
            request.Barcode,
            request.Name,
            request.TipoProducto,
            request.BaseCost,
            request.BasePrice,
            request.TaxRate,
            request.IsInventoryTracked,
            request.IdCategory,
            request.IdBrand,
            request.IdUnit,
            request.IdTribute,
            request.SaleType,
            request.StockMinimo,
            request.StockMaximo);

    private static UpdateProductRequest ToUpdate(ProductWriteRequest request)
        => new(
            request.Sku,
            request.Barcode,
            request.Name,
            request.TipoProducto,
            request.BaseCost,
            request.BasePrice,
            request.TaxRate,
            request.IsInventoryTracked,
            request.IdCategory,
            request.IdBrand,
            request.IdUnit,
            request.IdTribute,
            request.SaleType,
            request.StockMinimo,
            request.StockMaximo);

    private async Task EnsureBarcodesAvailableAsync(
        int tenantId,
        int? excludeProductId,
        ProductWriteRequest request,
        ProductPresentationTreeResult? tree,
        CancellationToken cancellationToken)
    {
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(request.Barcode))
        {
            codes.Add(request.Barcode.Trim());
        }

        if (tree is not null)
        {
            foreach (var node in tree.Nodes)
            {
                if (!string.IsNullOrWhiteSpace(node.Draft.Barcode))
                {
                    codes.Add(node.Draft.Barcode.Trim());
                }
            }
        }

        foreach (var code in codes)
        {
            await ProductBarcodeGuard.EnsureAvailableAsync(
                code,
                excludeProductId,
                tenantId,
                productRepository,
                presentationRepository,
                cancellationToken);
        }
    }

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");
}
