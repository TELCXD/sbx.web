using Sbx.Application.Sales;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Receipts;

public interface IInvoicePdfGenerator
{
    byte[] Generate(SaleDetailDto sale, TiendaDetailsDto tienda);
}
