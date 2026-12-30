# Only needed after editing Lens.hlsl. WPF loads the embedded shader at runtime.
$ErrorActionPreference='Stop'
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class HarborLensCompiler {
    [DllImport("d3dcompiler_47.dll", ExactSpelling=true)]
    static extern int D3DCompile(byte[] data,UIntPtr size,string name,IntPtr defines,IntPtr include,
        string entry,string target,uint flags,uint flags2,out IntPtr blob,out IntPtr errors);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr Address(IntPtr blob);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate UIntPtr Size(IntPtr blob);
    static byte[] Read(IntPtr blob) {
        var table=Marshal.ReadIntPtr(blob);
        var data=Marshal.GetDelegateForFunctionPointer<Address>(Marshal.ReadIntPtr(table,3*IntPtr.Size))(blob);
        var length=Marshal.GetDelegateForFunctionPointer<Size>(Marshal.ReadIntPtr(table,4*IntPtr.Size))(blob);
        var result=new byte[checked((int)length.ToUInt32())];
        Marshal.Copy(data,result,0,result.Length);
        return result;
    }
    public static byte[] Compile(byte[] source) {
        IntPtr blob,errors;
        var hr=D3DCompile(source,(UIntPtr)source.Length,"Lens.hlsl",IntPtr.Zero,IntPtr.Zero,
            "main","ps_2_0",0,0,out blob,out errors);
        try {
            if(hr<0 && errors!=IntPtr.Zero) throw new Exception(Encoding.UTF8.GetString(Read(errors)));
            Marshal.ThrowExceptionForHR(hr);
            return Read(blob);
        } finally {
            if(blob!=IntPtr.Zero)Marshal.Release(blob);
            if(errors!=IntPtr.Zero)Marshal.Release(errors);
        }
    }
}
"@
$base=Join-Path $PSScriptRoot '../Desktop/Lens'
[IO.File]::WriteAllBytes("$base.ps",[HarborLensCompiler]::Compile([IO.File]::ReadAllBytes("$base.hlsl")))
