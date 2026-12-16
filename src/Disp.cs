// IDispatch::Invoke по memid из tlb (путь, который реально работает с КОМПАСом:
// GetIDsOfNames на QI-указателях возвращает DISP_E_UNKNOWNNAME, memid — ок).
using System;
using System.Reflection;
using System.Runtime.InteropServices;

namespace KompasTextSearch
{
    public static class Disp
    {
        public const ushort METHOD = 1, PROPERTYGET = 2, PROPERTYPUT = 4;
        static readonly Guid IID_IDISPATCH = new Guid("00020400-0000-0000-C000-000000000046");
        static readonly Guid IID_NULL = Guid.Empty;
        const int VAR_SIZE = 24; // VARIANT на x64

        [ComImport, Guid("00020400-0000-0000-C000-000000000046"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IDisp
        {
            [PreserveSig] int GetTypeInfoCount(out uint pcTInfo);
            void GetTypeInfo(uint iTInfo, uint lcid, out IntPtr ppTInfo);
            void GetIDsOfNames([In] ref Guid rgiid,
                [In, MarshalAs(UnmanagedType.LPWStr)] string[] rgszNames,
                uint cNames, uint lcid, IntPtr rgDispId);
            [PreserveSig] int Invoke(int dispIdMember, [In] ref Guid riid,
                uint lcid, ushort wFlags, ref DISPPARAMS pDispParams,
                [Out, MarshalAs(UnmanagedType.Struct)] out object pVarResult,
                IntPtr pExcepInfo, IntPtr puArgErr);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct DISPPARAMS
        {
            public IntPtr rgvarg;
            public IntPtr rgdispidNamedArgs;
            public int cArgs;
            public int cNamedArgs;
        }

        public static object Invoke(object com, int memid, ushort flags, object[] args)
        {
            if (com == null) return null;
            IntPtr unk = IntPtr.Zero, pdisp = IntPtr.Zero;
            IntPtr rgvarg = IntPtr.Zero, rgnamed = IntPtr.Zero;
            try
            {
                unk = Marshal.GetIUnknownForObject(com);
                Guid g = IID_IDISPATCH;
                if (Marshal.QueryInterface(unk, ref g, out pdisp) != 0) return null;
                IDisp d = (IDisp)Marshal.GetTypedObjectForIUnknown(pdisp, typeof(IDisp));

                int n = args == null ? 0 : args.Length;
                DISPPARAMS dp = new DISPPARAMS();
                if (n > 0)
                {
                    rgvarg = Marshal.AllocHGlobal(n * VAR_SIZE);
                    for (int i = 0; i < n; i++)
                        Marshal.GetNativeVariantForObject(
                            args[i], (IntPtr)((long)rgvarg + (long)(n - 1 - i) * VAR_SIZE));
                    dp.rgvarg = rgvarg;
                    dp.cArgs = n;
                }
                if ((flags & PROPERTYPUT) != 0)
                {
                    rgnamed = Marshal.AllocHGlobal(4);
                    Marshal.WriteInt32(rgnamed, -3); // DISPID_PROPERTYPUT
                    dp.rgdispidNamedArgs = rgnamed;
                    dp.cNamedArgs = 1;
                }
                object result;
                Guid nullg = Guid.Empty;
                int hr = d.Invoke(memid, ref nullg, 0, flags, dp,
                    out result, IntPtr.Zero, IntPtr.Zero);
                if (hr != 0) return null;
                return result;
            }
            catch (Exception) { return null; }
            finally
            {
                if (rgvarg != IntPtr.Zero)
                {
                    int n = args == null ? 0 : args.Length;
                    for (int i = 0; i < n; i++)
                        try { VariantClear((IntPtr)((long)rgvarg + (long)i * VAR_SIZE)); }
                        catch (Exception) { }
                    Marshal.FreeHGlobal(rgvarg);
                }
                if (rgnamed != IntPtr.Zero) Marshal.FreeHGlobal(rgnamed);
                if (pdisp != IntPtr.Zero) Marshal.Release(pdisp);
                if (unk != IntPtr.Zero) Marshal.Release(unk);
            }
        }

        [DllImport("oleaut32.dll", PreserveSig = false)]
        static extern void VariantClear(IntPtr pvarg);

        // Вызов метода с выходными double*-параметрами (VT_R8|VT_BYREF).
        // Нужен для ksSheetToView(x, y, outX, outY): обычный InvokeMember
        // передаёт аргументы по значению и ауты теряет.
        public static bool InvokeOut(object com, int memid, object[] inArgs,
            int outCount, out double[] outs)
        {
            outs = new double[outCount];
            if (com == null) return false;
            int nIn = inArgs == null ? 0 : inArgs.Length;
            int n = nIn + outCount;
            IntPtr unk = IntPtr.Zero, pdisp = IntPtr.Zero, rgvarg = IntPtr.Zero;
            IntPtr[] outPtrs = new IntPtr[outCount];
            try
            {
                unk = Marshal.GetIUnknownForObject(com);
                Guid g = IID_IDISPATCH;
                if (Marshal.QueryInterface(unk, ref g, out pdisp) != 0) return false;
                IDisp d = (IDisp)Marshal.GetTypedObjectForIUnknown(pdisp, typeof(IDisp));
                DISPPARAMS dp = new DISPPARAMS();
                rgvarg = Marshal.AllocHGlobal(n * VAR_SIZE);
                // выходные: VT_BYREF на выделенные double
                for (int i = 0; i < outCount; i++)
                {
                    outPtrs[i] = Marshal.AllocHGlobal(8);
                    Marshal.WriteInt64(outPtrs[i], 0);
                    IntPtr slot = (IntPtr)((long)rgvarg +
                        (long)(n - 1 - (nIn + i)) * VAR_SIZE);
                    for (int b = 0; b < VAR_SIZE; b++) Marshal.WriteByte(slot, b, 0);
                    Marshal.WriteInt16(slot, 0x4005);      // VT_R8|VT_BYREF
                    Marshal.WriteIntPtr(slot, 8, outPtrs[i]);
                }
                for (int i = 0; i < nIn; i++)
                    Marshal.GetNativeVariantForObject(inArgs[i],
                        (IntPtr)((long)rgvarg + (long)(n - 1 - i) * VAR_SIZE));
                dp.rgvarg = rgvarg; dp.cArgs = n;
                object result; Guid nullg = Guid.Empty;
                int hr = d.Invoke(memid, ref nullg, 0, METHOD, dp,
                    out result, IntPtr.Zero, IntPtr.Zero);
                if (hr != 0) return false;
                for (int i = 0; i < outCount; i++)
                    outs[i] = BitConverter.Int64BitsToDouble(Marshal.ReadInt64(outPtrs[i]));
                return true;
            }
            catch (Exception) { return false; }
            finally
            {
                if (rgvarg != IntPtr.Zero)
                {
                    for (int i = 0; i < nIn; i++)
                        try { VariantClear((IntPtr)((long)rgvarg + (long)i * VAR_SIZE)); }
                        catch (Exception) { }
                    Marshal.FreeHGlobal(rgvarg);
                }
                for (int i = 0; i < outCount; i++)
                    if (outPtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(outPtrs[i]);
                if (pdisp != IntPtr.Zero) Marshal.Release(pdisp);
                if (unk != IntPtr.Zero) Marshal.Release(unk);
            }
        }

        public static bool TryInvoke(object com, int memid, ushort flags,
            object[] args, out object result)
        {
            result = null;
            if (com == null) return false;
            IntPtr unk = IntPtr.Zero, pdisp = IntPtr.Zero;
            IntPtr rgvarg = IntPtr.Zero, rgnamed = IntPtr.Zero;
            try
            {
                unk = Marshal.GetIUnknownForObject(com);
                Guid g = IID_IDISPATCH;
                if (Marshal.QueryInterface(unk, ref g, out pdisp) != 0) return false;
                IDisp d = (IDisp)Marshal.GetTypedObjectForIUnknown(pdisp, typeof(IDisp));
                int n = args == null ? 0 : args.Length;
                DISPPARAMS dp = new DISPPARAMS();
                if (n > 0)
                {
                    rgvarg = Marshal.AllocHGlobal(n * VAR_SIZE);
                    for (int i = 0; i < n; i++)
                        Marshal.GetNativeVariantForObject(
                            args[i], (IntPtr)((long)rgvarg + (long)(n - 1 - i) * VAR_SIZE));
                    dp.rgvarg = rgvarg; dp.cArgs = n;
                }
                if ((flags & PROPERTYPUT) != 0)
                {
                    rgnamed = Marshal.AllocHGlobal(4);
                    Marshal.WriteInt32(rgnamed, -3);
                    dp.rgdispidNamedArgs = rgnamed; dp.cNamedArgs = 1;
                }
                Guid nullg = Guid.Empty;
                int hr = d.Invoke(memid, ref nullg, 0, flags, dp,
                    out result, IntPtr.Zero, IntPtr.Zero);
                return hr == 0;
            }
            catch (Exception) { return false; }
            finally
            {
                if (rgvarg != IntPtr.Zero)
                {
                    int n = args == null ? 0 : args.Length;
                    for (int i = 0; i < n; i++)
                        try { VariantClear((IntPtr)((long)rgvarg + (long)i * VAR_SIZE)); }
                        catch (Exception) { }
                    Marshal.FreeHGlobal(rgvarg);
                }
                if (rgnamed != IntPtr.Zero) Marshal.FreeHGlobal(rgnamed);
                if (pdisp != IntPtr.Zero) Marshal.Release(pdisp);
                if (unk != IntPtr.Zero) Marshal.Release(unk);
            }
        }

        // ---- helpers with tlb tables ----
        public static object Qi(object o, string iface)
        {
            if (o == null) return null;
            Guid iid;
            if (!Tlb.Iid.TryGetValue(iface, out iid)) return null;
            IntPtr unk = IntPtr.Zero, p = IntPtr.Zero;
            try
            {
                unk = Marshal.GetIUnknownForObject(o);
                if (Marshal.QueryInterface(unk, ref iid, out p) != 0) return null;
                return Marshal.GetObjectForIUnknown(p);
            }
            catch (Exception) { return null; }
            finally
            {
                if (unk != IntPtr.Zero) Marshal.Release(unk);
                if (p != IntPtr.Zero) Marshal.Release(p);
            }
        }

        public static int Memid(string iface, string name)
        {
            if (iface == null) return int.MinValue;
            System.Collections.Generic.Dictionary<string, int> h;
            if (!Tlb.Mem.TryGetValue(iface, out h)) return int.MinValue;
            int id;
            if (!h.TryGetValue(name, out id)) return int.MinValue;
            return id;
        }

        public static object Prop(object o, string iface, string name)
        {
            int id = Memid(iface, name);
            if (id == int.MinValue) return null;
            object target = iface == "" ? o : Qi(o, iface);
            if (target == null) return null;
            return Invoke(target, id, METHOD | PROPERTYGET, null);
        }

        public static object PropArg(object o, string iface, string name, params object[] args)
        {
            int id = Memid(iface, name);
            if (id == int.MinValue) return null;
            object target = iface == "" ? o : Qi(o, iface);
            if (target == null) return null;
            return Invoke(target, id, METHOD | PROPERTYGET, args);
        }

        public static object Meth(object o, string iface, string name, params object[] args)
        {
            int id = Memid(iface, name);
            if (id == int.MinValue) return null;
            object target = iface == "" ? o : Qi(o, iface);
            if (target == null) return null;
            return Invoke(target, id, METHOD | PROPERTYGET, args);
        }

        public static bool PSet(object o, string iface, string name, object val)
        {
            int id = Memid(iface, name);
            if (id == int.MinValue) return false;
            object target = iface == "" ? o : Qi(o, iface);
            if (target == null) return false;
            object r;
            return TryInvoke(target, id, PROPERTYPUT, new object[] { val }, out r);
        }

        public static int CountOf(object coll, string iface)
        {
            object c = Prop(coll, iface, "Count");
            if (c == null) c = Meth(coll, iface, "GetCount");
            try { return Convert.ToInt32(c); } catch (Exception) { return 0; }
        }

        public static object ItemOf(object coll, string iface, int i)
        {
            return PropArg(coll, iface, "Item", i);
        }

        // late-bound через IDispatch default (работает для KompasObject API5)
        public static object LGet(object o, string name)
        {
            if (o == null) return null;
            try { return o.GetType().InvokeMember(name,
                BindingFlags.GetProperty, null, o, null); }
            catch (Exception) { return null; }
        }

        public static object LCall(object o, string name, params object[] args)
        {
            if (o == null) return null;
            try { return o.GetType().InvokeMember(name,
                BindingFlags.InvokeMethod, null, o, args); }
            catch (Exception) { return null; }
        }
    }
}
