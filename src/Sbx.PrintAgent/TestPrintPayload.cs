using System.Text;

namespace Sbx.PrintAgent;

public static class TestPrintPayload
{
    public static byte[] Create()
    {
        var text = "SBX PRINT AGENT\nPrueba de impresion\n\n\n";
        var bytes = new List<byte> { 0x1B, 0x40 };
        bytes.AddRange(Encoding.ASCII.GetBytes(text));
        bytes.AddRange([0x1D, 0x56, 0x00]);
        return bytes.ToArray();
    }
}
