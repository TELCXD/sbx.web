using System.Data;
using Dapper;
using Sbx.Application.Catalog;

namespace Sbx.IntegrationTests;

public class ProductPresentationMappingTests
{
    [Fact]
    public void ProductPresentationDto_MapsColumnsInConstructorOrder()
    {
        using var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("IdProducto", typeof(int));
        table.Columns.Add("IdPresentacionPadre", typeof(int));
        table.Columns.Add("ParentName", typeof(string));
        table.Columns.Add("Nombre", typeof(string));
        table.Columns.Add("FactorBase", typeof(decimal));
        table.Columns.Add("PrecioVenta", typeof(decimal));
        table.Columns.Add("CodigoBarras", typeof(string));
        table.Columns.Add("PermiteCantidadDecimal", typeof(bool));
        table.Columns.Add("EsBase", typeof(bool));
        table.Columns.Add("Activo", typeof(bool));
        table.Columns.Add("Orden", typeof(int));
        table.Columns.Add("CantidadEnPadre", typeof(decimal));
        table.Columns.Add("CodigoInterno", typeof(string));
        table.Columns.Add("PrecioPromocional", typeof(decimal));
        table.Columns.Add("PromocionInicio", typeof(DateTime));
        table.Columns.Add("PromocionFin", typeof(DateTime));
        table.Columns.Add("EsPrincipal", typeof(bool));
        table.Columns.Add("PromotionPrice", typeof(decimal));
        table.Columns.Add("PromotionName", typeof(string));
        table.Columns.Add("IdPromotion", typeof(int));
        table.Columns.Add("PromotionType", typeof(string));
        table.Columns.Add("PromotionValue", typeof(decimal));
        table.Columns.Add("PromotionEndDate", typeof(DateTime));
        table.Rows.Add(
            1,
            2,
            DBNull.Value,
            DBNull.Value,
            "Caja x10",
            10m,
            12000m,
            "BOX-10",
            false,
            false,
            true,
            1,
            10m,
            "CAJA-10",
            10000m,
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 31),
            true,
            9000m,
            "Promo caja",
            7,
            "Porcentaje",
            10m,
            new DateTime(2026, 12, 31));

        using var reader = table.CreateDataReader();
        var parser = reader.GetRowParser<ProductPresentationDto>();

        Assert.True(reader.Read());
        var item = parser(reader);

        Assert.Equal(1, item.Id);
        Assert.Equal("Caja x10", item.Nombre);
        Assert.Equal(9000m, item.PromotionPrice);
        Assert.Equal("Promo caja", item.PromotionName);
        Assert.Equal(7, item.IdPromotion);
        Assert.Equal("Porcentaje", item.PromotionType);
        Assert.Equal(10m, item.PromotionValue);
        Assert.Equal(new DateTime(2026, 12, 31), item.PromotionEndDate);
    }
}
