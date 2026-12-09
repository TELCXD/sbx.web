using Sbx.Application.Quotations;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Receipts;

public interface IQuotationPdfGenerator
{
    byte[] Generate(QuotationDetailDto quotation, TiendaDetailsDto tienda);
}
