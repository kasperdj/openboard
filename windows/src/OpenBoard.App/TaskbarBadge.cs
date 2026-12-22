using System;
using System.Runtime.InteropServices;
using OpenBoard.Core;

namespace OpenBoard.App;

/// The count on the app's taskbar button: how many work items are overdue or due today.
///
/// It is a taskbar overlay icon (ITaskbarList3.SetOverlayIcon), the one kind of taskbar badge an
/// app without a package identity can show. The icon is drawn by `BadgeArt` at the taskbar's small
/// icon size for the window's scaling. The taskbar keeps its own copy, so ours is freed at once.
public static class TaskbarBadge
{
    private const int SmallIconWidth = 49; // SM_CXSMICON
    private const uint IconVersion = 0x00030000;

    private static ITaskbarList3? taskbar;
    private static int shownCount = -1;
    private static int shownSize;
    private static IntPtr shownWindow;

    /// Shows `count` on the window's taskbar button, or clears the badge for zero. False when the
    /// taskbar did not take it, for example before the button exists; the next call tries again.
    public static bool Set(IntPtr window, int count)
    {
        if (window == IntPtr.Zero) return false;
        try
        {
            var size = Math.Max(16, GetSystemMetricsForDpi(SmallIconWidth, GetDpiForWindow(window)));
            count = Math.Max(count, 0);
            if (count == shownCount && size == shownSize && window == shownWindow) return true;
            taskbar ??= Create();
            int result;
            if (count == 0)
            {
                result = taskbar.SetOverlayIcon(window, IntPtr.Zero, null);
            }
            else
            {
                var png = AppIconArt.Png(BadgeArt.Render(count, size), size);
                var icon = CreateIconFromResourceEx(png, (uint)png.Length, true, IconVersion, size, size, 0);
                if (icon == IntPtr.Zero) return false;
                try
                {
                    result = taskbar.SetOverlayIcon(window, icon, BadgeArt.Description(count));
                }
                finally
                {
                    DestroyIcon(icon);
                }
            }
            if (result != 0) return false;
            (shownCount, shownSize, shownWindow) = (count, size, window);
            return true;
        }
        catch (Exception error) when (error is COMException or InvalidCastException or EntryPointNotFoundException or DllNotFoundException)
        {
            // No taskbar to talk to (a session without the shell): the app works without the badge.
            taskbar = null;
            return false;
        }
    }

    private static ITaskbarList3 Create()
    {
        var list = (ITaskbarList3)new TaskbarList();
        Marshal.ThrowExceptionForHR(list.HrInit());
        return list;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr CreateIconFromResourceEx(byte[] bits, uint size, [MarshalAs(UnmanagedType.Bool)] bool isIcon, uint version, int width, int height, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr icon);

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)]
    private class TaskbarList
    {
    }

    // Every method up to SetOverlayIcon is declared, in the interface's own order: a call goes to a
    // slot by position, so a missing one would send it to the wrong method.
    [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        [PreserveSig] int HrInit();
        [PreserveSig] int AddTab(IntPtr window);
        [PreserveSig] int DeleteTab(IntPtr window);
        [PreserveSig] int ActivateTab(IntPtr window);
        [PreserveSig] int SetActiveAlt(IntPtr window);
        [PreserveSig] int MarkFullscreenWindow(IntPtr window, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        [PreserveSig] int SetProgressValue(IntPtr window, ulong completed, ulong total);
        [PreserveSig] int SetProgressState(IntPtr window, int flags);
        [PreserveSig] int RegisterTab(IntPtr tab, IntPtr window);
        [PreserveSig] int UnregisterTab(IntPtr tab);
        [PreserveSig] int SetTabOrder(IntPtr tab, IntPtr insertBefore);
        [PreserveSig] int SetTabActive(IntPtr tab, IntPtr window, uint reserved);
        [PreserveSig] int ThumbBarAddButtons(IntPtr window, uint count, IntPtr buttons);
        [PreserveSig] int ThumbBarUpdateButtons(IntPtr window, uint count, IntPtr buttons);
        [PreserveSig] int ThumbBarSetImageList(IntPtr window, IntPtr imageList);
        [PreserveSig] int SetOverlayIcon(IntPtr window, IntPtr icon, [MarshalAs(UnmanagedType.LPWStr)] string? description);
    }
}
