namespace Sbx.Application.Receipts;

public interface ICashClosureTicketRenderer
{
    PosReceiptDocument Render(CashClosureTicketData data);
}
