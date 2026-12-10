using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ComandoPC.Platform.Windows.Storage;

/// <summary>
/// Proteção de dados do Windows (DPAPI), no escopo do usuário atual: só o mesmo usuário,
/// na mesma máquina, consegue decifrar. Usada para tudo o que é sensível (segredos, chave do certificado).
/// </summary>
public static class Dpapi
{
    private const int CryptprotectUiForbidden = 0x1;
    private static readonly byte[] Entropy = "ComandoPC.v1.dpapi"u8.ToArray();

    public static byte[] Protect(byte[] plain) => Transform(plain, protect: true);

    public static byte[] Unprotect(byte[] protectedData) => Transform(protectedData, protect: false);

    private static unsafe byte[] Transform(byte[] input, bool protect)
    {
        fixed (byte* pInput = input)
        fixed (byte* pEntropy = Entropy)
        {
            var inBlob = new DataBlob { cbData = input.Length, pbData = (IntPtr)pInput };
            var entropyBlob = new DataBlob { cbData = Entropy.Length, pbData = (IntPtr)pEntropy };
            var ok = protect
                ? CryptProtectData(ref inBlob, null, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptprotectUiForbidden, out var outBlob)
                : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entropyBlob, IntPtr.Zero, IntPtr.Zero, CryptprotectUiForbidden, out outBlob);
            if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error(), protect ? "CryptProtectData falhou" : "CryptUnprotectData falhou");

            try
            {
                var result = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                return result;
            }
            finally
            {
                LocalFree(outBlob.pbData);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DataBlob
    {
        public int cbData;
        public IntPtr pbData;
    }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptProtectData(ref DataBlob pDataIn, string? szDataDescr, ref DataBlob pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptUnprotectData(ref DataBlob pDataIn, IntPtr ppszDataDescr, ref DataBlob pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);
}

/// <summary>Arquivo cifrado com DPAPI e gravação atômica (arquivo temporário + substituição).</summary>
public static class ProtectedFile
{
    public static byte[]? Read(string path) => File.Exists(path) ? Dpapi.Unprotect(File.ReadAllBytes(path)) : null;

    public static void Write(string path, byte[] plain)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, Dpapi.Protect(plain));
        File.Move(temp, path, overwrite: true);
    }
}
