using System.Runtime.InteropServices;

namespace Game.Switch;

/// <summary>Asks the native runner to copy the content and assets packed in the NRO (ROMFS) to the SD folder, once per build.</summary>
internal static class EmbeddedContent
{
    [DllImport("__Internal", EntryPoint = "switch_extract_content", CallingConvention = CallingConvention.Cdecl)]
    private static extern int ExtractContent();

    public static void Ensure()
    {
        int result = ExtractContent();
        SwitchLog.Line(result switch
        {
            0 => "embedded content already on SD",
            1 => "embedded content copied from NRO ROMFS to SD",
            _ => $"embedded content extraction failed ({result}); see mono-aot.log",
        });
        if (result < 0) throw new IOException($"could not copy assets/content from the NRO to the SD card ({result})");
    }
}
