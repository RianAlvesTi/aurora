using System.Runtime.InteropServices;

namespace Aurora.Core;

/// <summary>
/// O Windhawk só muda a barra e o Iniciar enquanto o serviço dele ("Windhawk") está ligado.
/// Se ele parar (por exemplo, alguém clicou em "Sair" no ícone dele), as extensões param de carregar
/// e o visual volta ao normal mesmo com tudo instalado. Aqui a Aurora confere e liga de novo.
/// </summary>
public static class WindhawkServico
{
    const string Nome = "Windhawk";
    const uint ScConnect = 0x1, QueryStatus = 0x4, Start = 0x10, ChangeConfig = 0x2;
    const uint Running = 4, StartPending = 2, AutoStart = 2, NoChange = 0xFFFFFFFF;

    [StructLayout(LayoutKind.Sequential)]
    struct Status { public uint Type, State, Controls, Win32Exit, ServiceExit, CheckPoint, WaitHint; }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "OpenSCManagerW")]
    static extern nint OpenSCManager(string? machine, string? db, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "OpenServiceW")]
    static extern nint OpenService(nint scm, string name, uint access);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool QueryServiceStatus(nint svc, out Status status);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "StartServiceW")] [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool StartService(nint svc, uint argc, nint argv);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "ChangeServiceConfigW")] [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool ChangeServiceConfig(nint svc, uint type, uint start, uint error, string? path, string? group,
        nint tag, string? deps, string? user, string? pass, string? display);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool CloseServiceHandle(nint h);

    /// <summary>O serviço existe e está ligado (ou ligando)? Não precisa de permissão.</summary>
    public static bool Rodando
    {
        get
        {
            var scm = OpenSCManager(null, null, ScConnect);
            if (scm == 0) return true; // sem como conferir: não atrapalha
            try
            {
                var svc = OpenService(scm, Nome, QueryStatus);
                if (svc == 0) return false;
                try { return QueryServiceStatus(svc, out var s) && s.State is Running or StartPending; }
                finally { CloseServiceHandle(svc); }
            }
            finally { CloseServiceHandle(scm); }
        }
    }

    /// <summary>Só no modo com permissão: deixa o serviço ligando junto com o Windows e liga agora.</summary>
    public static bool LigarElevado()
    {
        var scm = OpenSCManager(null, null, ScConnect);
        if (scm == 0) return false;
        try
        {
            var svc = OpenService(scm, Nome, QueryStatus | Start | ChangeConfig);
            if (svc == 0) return false;
            try
            {
                ChangeServiceConfig(svc, NoChange, AutoStart, NoChange, null, null, 0, null, null, null, null);
                if (QueryServiceStatus(svc, out var s) && s.State is Running) return true;
                StartService(svc, 0, 0);
                for (int i = 0; i < 40; i++)
                {
                    if (QueryServiceStatus(svc, out s) && s.State == Running) return true;
                    Thread.Sleep(250);
                }
                return false;
            }
            finally { CloseServiceHandle(svc); }
        }
        finally { CloseServiceHandle(scm); }
    }
}
