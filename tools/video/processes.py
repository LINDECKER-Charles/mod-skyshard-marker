"""The programs that run on this machine, by name, from the Windows API: `tasklist` takes seconds, this a tenth of one."""
import ctypes
from ctypes import wintypes

GAME, BLENDER = "skyrimse.exe", "blender.exe"
PROCESSES = 2  # TH32CS_SNAPPROCESS


class Entry(ctypes.Structure):  # PROCESSENTRY32W
    _fields_ = [("size", wintypes.DWORD), ("usage", wintypes.DWORD), ("id", wintypes.DWORD), ("heap", ctypes.c_size_t),
                ("module", wintypes.DWORD), ("threads", wintypes.DWORD), ("parent", wintypes.DWORD),
                ("priority", wintypes.LONG), ("flags", wintypes.DWORD), ("name", wintypes.WCHAR * 260)]


kernel = ctypes.WinDLL("kernel32", use_last_error=True)
kernel.CreateToolhelp32Snapshot.argtypes = [wintypes.DWORD, wintypes.DWORD]
kernel.CreateToolhelp32Snapshot.restype = wintypes.HANDLE
kernel.Process32FirstW.argtypes = kernel.Process32NextW.argtypes = [wintypes.HANDLE, ctypes.POINTER(Entry)]
kernel.CloseHandle.argtypes = [wintypes.HANDLE]


def names():
    """The name of every program that runs, in lower case, once per process."""
    shot = kernel.CreateToolhelp32Snapshot(PROCESSES, 0)
    if shot == wintypes.HANDLE(-1).value:
        raise ctypes.WinError(ctypes.get_last_error())
    try:
        entry, found = Entry(size=ctypes.sizeof(Entry)), []
        more = kernel.Process32FirstW(shot, ctypes.byref(entry))
        while more:
            found.append(entry.name.lower())
            more = kernel.Process32NextW(shot, ctypes.byref(entry))
        return found
    finally:
        kernel.CloseHandle(shot)
