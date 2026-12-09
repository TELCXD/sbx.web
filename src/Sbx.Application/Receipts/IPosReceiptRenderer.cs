namespace Sbx.Application.Receipts;

public interface IPosReceiptRenderer
{
    PosReceiptDocument Render(PosReceiptData data);
}
