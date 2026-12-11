using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Tenancy;
using Sbx.Domain.Catalog;
using Sbx.Domain.Inventory;

namespace Sbx.Application.Inventory;

public sealed class AssemblePackageHandler(
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser,
    IProductRepository productRepository,
    IProductPackageRepository packageRepository,
    IPackageAssemblyRepository assemblyRepository,
    IStockRepository stockRepository,
    IProductPresentationRepository presentationRepository) : IAssemblePackageUseCase
{
    private const string AssemblyEntryType = "Armado de paquete";
    private const string AssemblyExitType = "Armado de paquete";
    private const string AnnulEntryType = "Anulación de armado";
    private const string AnnulExitType = "Anulación de armado";

    public async Task<PackageAssemblyPreview> PreviewAsync(
        int idTienda,
        int idProductoPaquete,
        decimal cantidad,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "inventario", "create");
        EnsureContext(idTienda);
        var tenantId = TenantScope.GetTenantId(currentUser);
        var package = await GetPackageAsync(idProductoPaquete, cancellationToken);
        var components = await packageRepository.GetComponentsAsync(
            tenantId,
            package.Id,
            cancellationToken);

        if (components.Count == 0)
        {
            return new PackageAssemblyPreview(
                package.Id,
                package.Name,
                cantidad,
                [],
                0m,
                0m,
                null,
                false,
                "El paquete no tiene componentes configurados.");
        }

        if (cantidad <= 0m || cantidad != decimal.Truncate(cantidad))
        {
            return new PackageAssemblyPreview(
                package.Id,
                package.Name,
                cantidad,
                [],
                0m,
                0m,
                null,
                false,
                "La cantidad a armar debe ser un número entero mayor que cero.");
        }

        var componentIds = components.Select(component => component.IdProducto).Distinct().ToArray();
        var products = (await productRepository.GetByIdsAsync(componentIds, cancellationToken))
            .ToDictionary(product => product.Id);

        var lines = new List<PackageAssemblyLinePreview>();
        var totalCost = 0m;
        DateOnly? suggestedExpiration = null;
        var canAssemble = true;
        var message = default(string);

        foreach (var component in components)
        {
            if (!products.TryGetValue(component.IdProducto, out var product))
            {
                canAssemble = false;
                message = $"El componente {component.ProductName} no existe o está inactivo.";
                lines.Add(new PackageAssemblyLinePreview(
                    component.IdProducto,
                    component.ProductName,
                    component.IdPresentacion,
                    component.PresentationName,
                    component.CantidadBase,
                    component.CantidadBase * cantidad,
                    0m,
                    0m));
                continue;
            }

            if (!product.IsInventoryTracked)
            {
                canAssemble = false;
                message = $"El componente {product.Name} no es inventariable.";
            }

            var required = decimal.Round(
                component.CantidadBase * cantidad,
                4,
                MidpointRounding.AwayFromZero);
            var lots = await stockRepository.GetLotsAsync(
                idTienda,
                product.Id,
                cancellationToken);
            var available = decimal.Round(
                lots.Sum(lot => lot.Available),
                4,
                MidpointRounding.AwayFromZero);
            var allocations = InventoryAllocationPolicy.Allocate(
                lots,
                required,
                allowShortage: true,
                shortageCost: product.BaseCost);
            var estimatedCost = decimal.Round(
                allocations.Sum(allocation => allocation.Quantity * allocation.Cost),
                4,
                MidpointRounding.AwayFromZero);
            totalCost += estimatedCost;

            foreach (var allocation in allocations.Where(allocation =>
                         allocation.Quantity > 0m
                         && allocation.Expiration != InventoryDates.NoExpiration))
            {
                if (suggestedExpiration is null || allocation.Expiration < suggestedExpiration.Value)
                {
                    suggestedExpiration = allocation.Expiration;
                }
            }

            if (available < required)
            {
                canAssemble = false;
                message = $"Stock insuficiente del componente {product.Name}.";
            }

            lines.Add(new PackageAssemblyLinePreview(
                product.Id,
                product.Name,
                component.IdPresentacion,
                component.PresentationName,
                component.CantidadBase,
                required,
                available,
                required > 0m
                    ? decimal.Round(estimatedCost / required, 4, MidpointRounding.AwayFromZero)
                    : 0m));
        }

        var unitCost = cantidad > 0m
            ? decimal.Round(totalCost / cantidad, 4, MidpointRounding.AwayFromZero)
            : 0m;

        return new PackageAssemblyPreview(
            package.Id,
            package.Name,
            cantidad,
            lines,
            totalCost,
            unitCost,
            suggestedExpiration,
            canAssemble,
            canAssemble ? null : message ?? "No hay stock suficiente para armar el paquete.");
    }

    public async Task<PackageAssemblyResult> ExecuteAsync(
        PackageAssemblyRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "inventario", "create");
        EnsureContext(request.IdTienda);
        ValidateRequest(request);

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        var tenantId = TenantScope.GetTenantId(currentUser);
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);
        var package = await GetPackageAsync(request.IdProductoPaquete, cancellationToken);
        var components = await packageRepository.GetComponentsAsync(
            tenantId,
            package.Id,
            cancellationToken);
        if (components.Count == 0)
        {
            throw new InvalidOperationException("El paquete no tiene componentes configurados.");
        }

        var componentIds = components.Select(component => component.IdProducto).Distinct().ToArray();
        var products = (await productRepository.GetByIdsAsync(componentIds, cancellationToken))
            .ToDictionary(product => product.Id);

        var allocationsByComponent = new List<ComponentAllocation>();
        var totalCost = 0m;

        foreach (var component in components)
        {
            if (!products.TryGetValue(component.IdProducto, out var product))
            {
                throw new InvalidOperationException(
                    $"El componente {component.ProductName} no existe o está inactivo.");
            }

            if (!product.IsInventoryTracked)
            {
                throw new InvalidOperationException(
                    $"El componente {product.Name} no es inventariable.");
            }

            var required = decimal.Round(
                component.CantidadBase * request.Cantidad,
                4,
                MidpointRounding.AwayFromZero);
            var lots = await stockRepository.GetLotsAsync(
                request.IdTienda,
                product.Id,
                cancellationToken);

            IReadOnlyList<StockAllocation> allocations;
            try
            {
                allocations = InventoryAllocationPolicy.Allocate(lots, required);
            }
            catch (InvalidOperationException)
            {
                throw new InvalidOperationException(
                    $"Stock insuficiente del componente {product.Name}.");
            }

            totalCost += allocations.Sum(allocation => allocation.Quantity * allocation.Cost);
            allocationsByComponent.Add(new ComponentAllocation(
                product,
                component,
                allocations,
                required));
        }

        var roundedTotal = decimal.Round(totalCost, 4, MidpointRounding.AwayFromZero);
        var unitCost = decimal.Round(
            roundedTotal / request.Cantidad,
            4,
            MidpointRounding.AwayFromZero);

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var idArmado = await assemblyRepository.CreateHeaderAsync(
                tenantId,
                request.IdTienda,
                package.Id,
                request.Cantidad,
                request.Expiration,
                roundedTotal,
                unitCost,
                request.Comentario,
                userId,
                now,
                cancellationToken);

            var numero = $"ARM-{idArmado:D6}";
            await assemblyRepository.UpdateNumberAsync(
                tenantId,
                idArmado,
                numero,
                userId,
                now,
                cancellationToken);

            foreach (var componentAllocation in allocationsByComponent)
            {
                var factor = componentAllocation.Component.FactorPresentacion > 0m
                    ? componentAllocation.Component.FactorPresentacion
                    : 1m;
                foreach (var allocation in componentAllocation.Allocations)
                {
                    await assemblyRepository.CreateDetailAsync(
                        tenantId,
                        idArmado,
                        componentAllocation.Product.Id,
                        componentAllocation.Component.IdPresentacion,
                        componentAllocation.Component.PresentationName,
                        factor,
                        allocation.Quantity,
                        decimal.Round(allocation.Quantity / factor, 4, MidpointRounding.AwayFromZero),
                        componentAllocation.Component.CantidadBase,
                        allocation.Cost,
                        allocation.Lot,
                        allocation.Expiration,
                        userId,
                        now,
                        cancellationToken);
                }
            }

            var idTipoSalida = await stockRepository.GetExitTypeIdAsync(
                AssemblyExitType,
                cancellationToken);
            foreach (var componentAllocation in allocationsByComponent)
            {
                var factor = componentAllocation.Component.FactorPresentacion > 0m
                    ? componentAllocation.Component.FactorPresentacion
                    : 1m;
                await stockRepository.CreateOutputAsync(
                    new StockOutputHeader(
                        request.IdTienda,
                        componentAllocation.Product.Id,
                        $"Armado {numero}",
                        userId,
                        componentAllocation.Allocations,
                        idTipoSalida,
                        null,
                        componentAllocation.Component.IdPresentacion,
                        componentAllocation.Component.PresentationName,
                        factor,
                        decimal.Round(
                            componentAllocation.Required / factor,
                            4,
                            MidpointRounding.AwayFromZero),
                        NumFactura: numero),
                    cancellationToken);
            }

            var presentations = await presentationRepository.GetByProductAsync(
                tenantId,
                package.Id,
                includeInactive: false,
                cancellationToken);
            var packagePresentation = presentations.FirstOrDefault(item => item.EsBase)
                ?? presentations.FirstOrDefault(item => item.EsPrincipal)
                ?? presentations.FirstOrDefault();

            var idTipoEntrada = await stockRepository.GetEntryTypeIdAsync(
                AssemblyEntryType,
                cancellationToken);
            await stockRepository.CreateReceiptAsync(
                new StockReceiptHeader(
                    request.IdTienda,
                    idTipoEntrada,
                    null,
                    null,
                    numero,
                    $"Armado {numero}",
                    userId,
                    [
                        new StockReceiptLine(
                            package.Id,
                            numero,
                            request.Expiration ?? StockReceiptLine.NoExpiration,
                            request.Cantidad,
                            unitCost,
                            0m,
                            0m,
                            packagePresentation?.Id,
                            packagePresentation?.Nombre,
                            packagePresentation?.FactorBase ?? 1m,
                            request.Cantidad,
                            request.Cantidad)
                    ]),
                cancellationToken);

            await session.CommitAsync(cancellationToken);
            return new PackageAssemblyResult(
                idArmado,
                numero,
                numero,
                request.Cantidad,
                roundedTotal,
                unitCost);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<PackageAssemblyListItem>> ListAsync(
        int idTienda,
        string? term,
        bool includeAnnulled,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "inventario", "read");
        EnsureContext(idTienda);
        return await assemblyRepository.ListAsync(
            TenantScope.GetTenantId(currentUser),
            idTienda,
            string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
            includeAnnulled,
            Math.Clamp(take, 1, 500),
            cancellationToken);
    }

    public async Task AnnulAsync(
        int idTienda,
        int idArmado,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "inventario", "create");
        EnsureContext(idTienda);

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        var tenantId = TenantScope.GetTenantId(currentUser);
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var now = await clock.NowAsync(cancellationToken);

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var assembly = await assemblyRepository.GetByIdAsync(
                tenantId,
                idTienda,
                idArmado,
                cancellationToken)
                ?? throw new InvalidOperationException("El armado no existe o no está disponible.");

            if (!string.Equals(assembly.Estado, "REGISTRADO", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("El armado ya fue anulado.");
            }

            if (await assemblyRepository.HasSalesForLotAsync(
                    tenantId,
                    idTienda,
                    assembly.IdProductoPaquete,
                    assembly.Lote,
                    cancellationToken))
            {
                throw new InvalidOperationException(
                    "No se puede anular el armado porque su lote ya tiene ventas o ventas suspendidas.");
            }

            var packageLots = await stockRepository.GetLotsAsync(
                idTienda,
                assembly.IdProductoPaquete,
                cancellationToken);
            var expiration = assembly.Expiration ?? InventoryDates.NoExpiration;
            var packageLot = packageLots.FirstOrDefault(lot =>
                string.Equals(lot.Lot, assembly.Lote, StringComparison.OrdinalIgnoreCase)
                && lot.Expiration == expiration);
            if (packageLot is null || packageLot.Available < assembly.Cantidad)
            {
                throw new InvalidOperationException(
                    "No se puede anular el armado porque el stock del paquete ya no está disponible.");
            }

            var idTipoEntrada = await stockRepository.GetEntryTypeIdAsync(
                AnnulEntryType,
                cancellationToken);
            await stockRepository.CreateReceiptAsync(
                new StockReceiptHeader(
                    idTienda,
                    idTipoEntrada,
                    null,
                    null,
                    assembly.Numero,
                    $"Anulación armado {assembly.Numero}",
                    userId,
                    assembly.Components.Select(component =>
                    {
                        var factor = component.FactorPresentacion > 0m
                            ? component.FactorPresentacion
                            : 1m;
                        return new StockReceiptLine(
                            component.IdProducto,
                            string.IsNullOrWhiteSpace(component.Lot) ? "DEVOLUCION" : component.Lot,
                            component.Expiration,
                            component.CantidadBase,
                            component.CostoUnitario,
                            0m,
                            0m,
                            component.IdPresentacion,
                            component.PresentationName,
                            factor,
                            component.CantidadBase,
                            decimal.Round(
                                component.CantidadBase / factor,
                                4,
                                MidpointRounding.AwayFromZero));
                    }).ToList()),
                cancellationToken);

            var idTipoSalida = await stockRepository.GetExitTypeIdAsync(
                AnnulExitType,
                cancellationToken);
            await stockRepository.CreateOutputAsync(
                new StockOutputHeader(
                    idTienda,
                    assembly.IdProductoPaquete,
                    $"Anulación armado {assembly.Numero}",
                    userId,
                    [new StockAllocation(assembly.Lote, expiration, assembly.Cantidad, assembly.CostoUnitario)],
                    idTipoSalida,
                    null,
                    null,
                    null,
                    1m,
                    assembly.Cantidad,
                    NumFactura: assembly.Numero),
                cancellationToken);

            await assemblyRepository.MarkAnnulledAsync(
                tenantId,
                idArmado,
                userId,
                now,
                cancellationToken);
            await session.CommitAsync(cancellationToken);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<Product> GetPackageAsync(int idProducto, CancellationToken cancellationToken)
    {
        var products = await productRepository.GetByIdsAsync([idProducto], cancellationToken);
        var product = products.FirstOrDefault()
            ?? throw new InvalidOperationException("El paquete no existe o está inactivo.");

        if (!string.Equals(product.TipoProducto, ProductTypes.Paquete, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("El producto seleccionado no es un paquete.");
        }

        if (!product.IsInventoryTracked)
        {
            throw new InvalidOperationException(
                "El paquete debe ser inventariable para poder armarlo.");
        }

        return product;
    }

    private void EnsureContext(int idTienda)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
    }

    private static void ValidateRequest(PackageAssemblyRequest request)
    {
        if (request.IdTienda <= 0)
        {
            throw new ArgumentException("La tienda es inválida.", nameof(request));
        }

        if (request.IdProductoPaquete <= 0)
        {
            throw new ArgumentException("El paquete es inválido.", nameof(request));
        }

        if (request.Cantidad <= 0m || request.Cantidad != decimal.Truncate(request.Cantidad))
        {
            throw new ArgumentException(
                "La cantidad a armar debe ser un número entero mayor que cero.",
                nameof(request));
        }

        if (request.Comentario?.Trim().Length > 255)
        {
            throw new ArgumentException(
                "El comentario no puede superar 255 caracteres.",
                nameof(request));
        }
    }

    private sealed record ComponentAllocation(
        Product Product,
        ProductPackageComponentDto Component,
        IReadOnlyList<StockAllocation> Allocations,
        decimal Required);
}
