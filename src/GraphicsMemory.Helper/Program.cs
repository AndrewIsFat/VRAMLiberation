// The only part that runs with admin rights. It accepts three requests and nothing else:
//   raise F C  (F 1-10, C 1-5)    undo ID    default
// Each can end with --without-restore-point. The exit code says what happened (HelperResult).
using System.Security.Principal;
using GraphicsMemory.Core;

try
{
    if (HelperRequest.Parse(args) is not { } request) return (int)HelperResult.BadRequest;
    using (var me = WindowsIdentity.GetCurrent()) if (!new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator)) return (int)HelperResult.BadRequest;
    using var one = new Mutex(false, @"Global\GraphicsMemory.Helper");
    bool mine; try { mine = one.WaitOne(0); } catch (AbandonedMutexException) { mine = true; }
    if (!mine) return (int)HelperResult.BadRequest;
    try
    {
        if (!FolderGuard.Prepare(BackupFolder.Default)) return (int)HelperResult.FolderNotSafe;
        return (int)new ChangeEngine(RegistryLimitStore.Windows(), new BackupFolder(BackupFolder.Default), new GraphicsMemory.Helper.WindowsRestorePoints()).Run(request);
    }
    finally { one.ReleaseMutex(); }
}
catch (Exception) { return (int)HelperResult.Unexpected; }
