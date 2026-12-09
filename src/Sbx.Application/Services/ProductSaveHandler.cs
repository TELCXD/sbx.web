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
        ProductInitialStockDraft? initialStock = null);

    Task UpdateAsync(
        int id,
        ProductWriteRequest request,
        ProductStockMovement? movement,
        int idTienda,
        CancellationToken cancellationToken,
        IReadOnlyList<ProductPresentationNodeDraft>? presentations = null,
        ProductInitialStockDraft? initialStock = null,
        decimal? principalPrice = null);
}

public sealed class ProductSaveHandler(
    IDbSession session,
    ICurrentUser currentUser,
    IClock clock,
    IProductCommands productCommands,
    IProductRepository productRepository,
    IProductPresentationRepository presentationRepository,
    IInventoryMovementUseCase inventoryMovement,
    IStockRepository stockRepository) : IProductSaveUseCase
{
    public async Task<int> CreateAsync(
        ProductWriteRequest request,
        ProductStockMovement? movement,
        int idTienda,
        CancellationToken cancellationToken,
        IReadOnlyList<ProductPresentationNodeDraft>? presentations = null,
        ProductInitialStockDraft? initialStock = null)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        Validate(request, movement, idTienda);

        ProductPresentationTreeResult? tree = null;
        if (presentations is { Count: > 0 })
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

            if (tree is not null)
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

            await ApplyMovementAsync(id, request.BaseCost, movement, idTienda, cancellationToken);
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
        decimal? principalPrice = null)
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

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var tenantId = TenantScope.GetTenantId(currentUser);
            var now = await clock.NowAsync(cancellationToken);
            ProductPresentationTreeResult? tree = null;
            ProductPresentationDto? legacyPrincipal = null;

            if (presentations is { Count: > 0 })
            {
                tree = ProductPresentationTreeCalculator.Calculate(presentations);
                request = request with { BasePrice = tree.BasePrice };
            }

            await EnsureBarcodesAvailableAsync(
                tenantId,
                id,
                request,
                tree,
                cancellationToken);

            if (presentations is not { Count: > 0 } && principalPrice is not null)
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
            await session.CommitAsync(cancellationToken);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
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
