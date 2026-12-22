using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

// A private, non-inheritable lifetime handle. Windows closes it on client crash too.
internal static class CoreJob {
    [StructLayout(LayoutKind.Sequential)]
    struct BasicLimits {
        public long ProcessTime,JobTime;
        public uint Flags;
        public UIntPtr MinWorkingSet,MaxWorkingSet;
        public uint ProcessLimit;
        public UIntPtr Affinity;
        public uint Priority,Scheduling;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ExtendedLimits {
        public BasicLimits Basic;
        public ulong ReadOps,WriteOps,OtherOps,ReadBytes,WriteBytes,OtherBytes;
        public UIntPtr ProcessMemory,JobMemory,PeakProcessMemory,PeakJobMemory;
    }
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern SafeFileHandle CreateJobObjectW(IntPtr attributes,IntPtr name);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetInformationJobObject(SafeFileHandle job,int info,ref ExtendedLimits limits,int length);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool AssignProcessToJobObject(SafeFileHandle job,SafeProcessHandle process);

    public static SafeFileHandle Bind(Process child){
        var job=CreateJobObjectW(IntPtr.Zero,IntPtr.Zero);
        try{
            var limits=new ExtendedLimits();
            limits.Basic.Flags=0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            if(job.IsInvalid || !SetInformationJobObject(job,9,ref limits,Marshal.SizeOf<ExtendedLimits>()) ||
               !AssignProcessToJobObject(job,child.SafeHandle))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            return job;
        }catch{job.Dispose();throw;}
    }
}
