using System.Runtime.InteropServices;

namespace AuroraAjudante;

/// <summary>
/// Entrega um quadro pequeno à placa de vídeo, que estica para a tela toda (Direct3D 11 + DXGI).
/// Usado pelo papel animado: no Windows 11 24H2+ a camada da Área de Trabalho só mostra janelas
/// que apresentam a imagem pela placa de vídeo. Chamadas COM feitas direto pela tabela de funções,
/// sem bibliotecas extras, para o ajudante continuar pequeno.
/// </summary>
unsafe sealed class Dx : IDisposable
{
    nint _device, _context, _swap;
    readonly int _w, _h;

    [DllImport("d3d11.dll")]
    static extern int D3D11CreateDevice(nint adapter, int driverType, nint software, uint flags, nint levels, uint numLevels,
        uint sdk, out nint device, out int level, out nint context);

    [StructLayout(LayoutKind.Sequential)]
    struct DXGI_SWAP_CHAIN_DESC1
    {
        public uint Width, Height, Format;
        public int Stereo;
        public uint SampleCount, SampleQuality, BufferUsage, BufferCount, Scaling, SwapEffect, AlphaMode, Flags;
    }

    static readonly Guid IID_IDXGIDevice = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");
    static readonly Guid IID_IDXGIFactory2 = new("50c83a1c-e072-4c48-87b0-3630fa36a6d0");
    static readonly Guid IID_ID3D11Texture2D = new("6f15aaf2-d208-4e89-9ab4-489535d34f9c");

    Dx(int w, int h) { _w = w; _h = h; }

    /// <summary>Cria a ligação com a placa de vídeo para a janela. Devolve null se não der (aí usa o jeito antigo).</summary>
    public static Dx? Create(nint hwnd, int w, int h)
    {
        var dx = new Dx(w, h);
        try
        {
            // 5 = WARP (o Windows faz na CPU, sem carregar o programa da placa de vídeo, que ocupa ~50 MB e não devolve);
            // 1 = HARDWARE. 0x20 = BGRA_SUPPORT; 7 = D3D11_SDK_VERSION
            int tipo = Environment.GetEnvironmentVariable("AURORA_PAPEL_PLACA") == "1" ? 1 : 5;
            if (D3D11CreateDevice(0, tipo, 0, 0x20, 0, 0, 7, out dx._device, out _, out dx._context) < 0
                && D3D11CreateDevice(0, tipo == 5 ? 1 : 5, 0, 0x20, 0, 0, 7, out dx._device, out _, out dx._context) < 0) return null;
            nint dxgiDevice = 0, adapter = 0, factory = 0;
            try
            {
                var iid = IID_IDXGIDevice;
                if (QI(dx._device, &iid, &dxgiDevice) < 0) return null;
                // IDXGIDevice::GetAdapter (7)
                if (((delegate* unmanaged[Stdcall]<nint, nint*, int>)VT(dxgiDevice, 7))(dxgiDevice, &adapter) < 0) return null;
                // IDXGIObject::GetParent (6) -> IDXGIFactory2
                var iidF = IID_IDXGIFactory2;
                if (((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)VT(adapter, 6))(adapter, &iidF, &factory) < 0) return null;

                var desc = new DXGI_SWAP_CHAIN_DESC1
                {
                    Width = (uint)w, Height = (uint)h,
                    Format = 87,            // B8G8R8A8_UNORM: o mesmo formato do nosso desenho
                    SampleCount = 1,
                    BufferUsage = 0x20,     // RENDER_TARGET_OUTPUT
                    BufferCount = 1,
                    Scaling = 0,            // STRETCH: a placa estica para o tamanho da janela
                    SwapEffect = 0,         // DISCARD (modo "blt", o que a Microsoft indica para esta camada)
                    AlphaMode = 0,
                };
                nint swap = 0;
                // IDXGIFactory2::CreateSwapChainForHwnd (15)
                var hr = ((delegate* unmanaged[Stdcall]<nint, nint, nint, DXGI_SWAP_CHAIN_DESC1*, nint, nint, nint*, int>)VT(factory, 15))(
                    factory, dx._device, hwnd, &desc, 0, 0, &swap);
                if (hr < 0) { LastError = hr; return null; }
                dx._swap = swap;
                // IDXGIFactory::MakeWindowAssociation (8): 7 = não reagir a Alt+Enter etc.
                ((delegate* unmanaged[Stdcall]<nint, nint, uint, int>)VT(factory, 8))(factory, hwnd, 7);
            }
            finally
            {
                Release(factory); Release(adapter); Release(dxgiDevice);
            }
            var ok = dx;
            dx = null!;
            return ok;
        }
        finally { dx?.Dispose(); }
    }

    public static int LastError { get; private set; }

    /// <summary>Copia o quadro (w x h, 4 bytes por ponto) para a placa de vídeo e mostra.</summary>
    public bool Present(uint* pixels)
    {
        if (_swap == 0) return false;
        nint tex = 0;
        var iid = IID_ID3D11Texture2D;
        // IDXGISwapChain::GetBuffer (9)
        if (((delegate* unmanaged[Stdcall]<nint, uint, Guid*, nint*, int>)VT(_swap, 9))(_swap, 0, &iid, &tex) < 0) return false;
        // ID3D11DeviceContext::UpdateSubresource (48)
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, nint, void*, uint, uint, void>)VT(_context, 48))(
            _context, tex, 0, 0, pixels, (uint)(_w * 4), 0);
        Release(tex);
        // IDXGISwapChain::Present (8): sem esperar a tela, o relógio do ajudante já controla o ritmo
        var hr = ((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)VT(_swap, 8))(_swap, 0, 0);
        LastError = hr;
        return hr >= 0;
    }

    public void Dispose()
    {
        Release(_swap); Release(_context); Release(_device);
        _swap = _context = _device = 0;
    }

    static nint VT(nint obj, int index) => (*(nint**)obj)[index];

    static int QI(nint obj, Guid* iid, nint* result) =>
        ((delegate* unmanaged[Stdcall]<nint, Guid*, nint*, int>)VT(obj, 0))(obj, iid, result);

    static void Release(nint obj)
    {
        if (obj != 0) ((delegate* unmanaged[Stdcall]<nint, uint>)VT(obj, 2))(obj);
    }
}
