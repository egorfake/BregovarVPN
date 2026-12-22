using System.Diagnostics;
using System.Runtime.InteropServices;

internal static class CoreShutdown {
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool AttachConsole(uint id);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool FreeConsole();
    [DllImport("kernel32.dll",SetLastError=true)] static extern uint GetConsoleProcessList([Out]uint[] ids,uint length);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool SetConsoleCtrlHandler(Handler callback,bool add);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool GenerateConsoleCtrlEvent(uint code,uint group);

    delegate bool Handler(uint code);
    static readonly Handler ignore=code=>code==1;
    // Only signal the dedicated headless console of our own child.
    public static bool Interrupt(Process child){
        if(child.HasExited)return true;
        uint id=(uint)child.Id;
        if(!AttachConsole(id))return false;
        try{
            uint[] ids=new uint[3];
            if(GetConsoleProcessList(ids,3)!=2 || !ids.Contains(id) ||
               !ids.Contains((uint)Environment.ProcessId) || child.HasExited)return false;
            if(!SetConsoleCtrlHandler(ignore,true))return false;
            try{return GenerateConsoleCtrlEvent(1,0) && child.WaitForExit(3000);}
            finally{SetConsoleCtrlHandler(ignore,false);}
        }finally{FreeConsole();}
    }
}
