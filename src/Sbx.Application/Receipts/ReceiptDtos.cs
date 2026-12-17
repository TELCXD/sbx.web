namespace Sbx.Application.Receipts;

public sealed record PosReceiptLine(
    string ProductName,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal Total,
    string? PromotionName = null,
    string? ProductCode = null);

public sealed record PosReceiptPayment(
    string MethodName,
    decimal Amount,
    decimal Received = 0m,
    DateTime? CreatedAt = null);

public sealed record PosReceiptData(
    string StoreName,
    string? StoreDocument,
    string? StoreAddress,
    string? StorePhone,
    string Number,
    DateTime CreationDate,
    string? ClientName,
    string? SellerName,
    IReadOnlyList<PosReceiptLine> Lines,
    IReadOnlyList<PosReceiptPayment> Payments,
    decimal Total,
    decimal Paid,
    int Width,
    string Footer,
    int BottomLines,
    string PrinterName,
    string DocumentLabel = "Factura",
    string? SecondaryDateLabel = null,
    DateTime? SecondaryDate = null,
    bool ShowPayments = true,
    string? Disclaimer = null,
    bool OpenCashDrawer = false,
    decimal? PendingBalance = null,
    string? UserName = null,
    int? CurrentPaymentNumber = null,
    bool ShowPaymentNumbers = false,
    bool ShowPaymentList = true,
    bool ShowPaymentMethodOnReceived = false);

public sealed record PosReceiptDocument(
    string Text,
    byte[] EscPosBytes,
    string Number);

public sealed record PosReceiptResult(
    bool TxtGenerated,
    string? TxtPath,
    string? TxtError,
    bool Printed,
    string? PrintError,
    string? PrinterName,
    long? PrintJobId = null,
    bool Queued = false);
