using System.IO;
using System.Text;
using JayLu.Models;

namespace JayLu.Services;

/// <summary>
/// Traduz o que deu errado em uma explicação e um passo a passo.
///
/// As causas vêm dos códigos de saída do runtime e das marcas no log
/// (device removed, falha de assinatura de raiz, shader heap, memória de
/// vídeo, watchdog do jogo). A saída é sempre: o que aconteceu, por quê,
/// o que fazer — sem jargão.
/// </summary>
public static class Diagnosis
{
    public sealed record Problem(string Title, string What, string Why, IReadOnlyList<string> Steps, bool IsCrash);

    public static Problem? FromExit(int exitCode, string logText, LaunchProfile profile)
    {
        var code = (uint)exitCode;

        return code switch
        {
            0xC0000135 => MissingDll(),
            0xC000007B => BadImageFormat(),
            0x887A0005 => DeviceRemoved(profile),
            0x887E0003 => NoDevice(),
            0xC0000005 => AccessViolation(),
            0xC0000409 => Abort(),
            0x80000003 => Breakpoint(),
            0x887A0020 or 0x887A0022 => DriverHang(),
            _ when logText.Contains("no replacement shaders", StringComparison.OrdinalIgnoreCase) => NoShaders(),
            _ when logText.Contains("failed printing to stderr", StringComparison.OrdinalIgnoreCase) => Pipe(),
            _ when exitCode == -1 => Watchdog(),
            _ => null,
        };
    }

    /// <summary>Problemas que dá para ver antes de abrir.</summary>
    public static IReadOnlyList<Problem> BeforeLaunch(LaunchProfile p, Hardware hw)
    {
        var found = new List<Problem>();

        if (hw.GpuVramMb is > 0 and < 8 * 1024 && p.TextureDetail == TextureDetail.Full)
            found.Add(new Problem(
                "Texturas completas numa placa de menos de 8 GB",
                "O perfil pede o detalhe máximo de texturas, mas a placa tem pouca memória de vídeo.",
                "Texturas completas ocupam memória que a placa não tem, e o jogo cai por falta dela.",
                new[] { "Abra a aba Ajustes.", "Em Detalhe das texturas, escolha Um nível abaixo.", "Salve o perfil." },
                IsCrash: false));

        if (hw.IsNvidia && !hw.NvidiaShaderHeapFixed)
            found.Add(new Problem(
                "Ajuste da NVIDIA não aplicado",
                "A NVIDIA limita a memória de shaders por padrão e o jogo cai pouco depois do carregamento.",
                "Sem esse ajuste o driver remove a placa durante o jogo (erro 0x887A0005).",
                new[]
                {
                    "Abra a aba Ferramentas.",
                    "Clique em Aplicar 1 GiB (ou 2 GiB, se sua placa tiver 12 GB ou mais).",
                    "Confirme a janela de administrador do Windows.",
                },
                IsCrash: false));

        if (hw.RamMb is > 0 and < 12 * 1024)
            found.Add(new Problem(
                "Pouca memória RAM",
                $"Esta máquina tem {hw.RamMb / 1024} GB de RAM e o jogo usa memória emprestada da placa.",
                "Com pouca RAM, o sistema começa a usar o disco e o jogo engasga ou fecha.",
                new[] { "Feche o navegador, o Discord e o que mais estiver aberto.", "Abra só o jogo." },
                IsCrash: false));

        return found;
    }

    static Problem DeviceRemoved(LaunchProfile p) => new(
        "A placa de vídeo foi removida pelo sistema",
        "O jogo estava rodando e o Windows derrubou a placa (erro 0x887A0005).",
        "Quase sempre é falta de memória de vídeo: o preset pede mais do que a placa tem.",
        new[]
        {
            p.Console == ConsoleKind.SeriesX ? "Troque o perfil para um Série S." : "Diminua o detalhe das texturas um nível.",
            "Feche navegador, Discord e sobreposições (Overwolf, gravação).",
            "Se for NVIDIA, aplique o ajuste em Ferramentas com o jogo fechado.",
            "Abra de novo.",
        },
        IsCrash: true);

    static Problem MissingDll() => new(
        "Falta uma DLL obrigatória no Windows ou na pasta do larp",
        "O Windows não conseguiu iniciar o motor porque faltou uma biblioteca DLL (erro 0xC0000135).",
        "Quase sempre é falta do Microsoft Visual C++ Redistributable 2015–2022 (x64) (VCRUNTIME140.dll / MSVCP140.dll) ou porque foi baixado só o executável/UPDATE.zip em vez do pacote FULL.zip do larp (ou o Windows Defender apagou alguma DLL).",
        new[]
        {
            "Instale o Microsoft Visual C++ Redistributable 2015–2022 (x64): https://aka.ms/vs/17/release/vc_redist.x64.exe e reinicie o PC.",
            "Baixe o pacote COMPLETO (...-FULL.zip, não UPDATE.zip nem Source code) do larp em https://github.com/gamingwithhomie/larp/releases/latest e extraia tudo para uma pasta fixa.",
            "Confira no Histórico de proteção do Windows Defender se alguma DLL foi colocada em quarentena e adicione a pasta do larp nas Exclusões.",
        },
        IsCrash: true);

    static Problem BadImageFormat() => new(
        "DLL incompatível (32 bits vs 64 bits)",
        "O Windows recusou carregar uma DLL com arquitetura errada (erro 0xC000007B).",
        "Acontece quando está instalada apenas a versão x86 (32 bits) do Visual C++ Redistributable ou há DLL corrompida/trocada na pasta.",
        new[]
        {
            "Instale o Microsoft Visual C++ Redistributable 2015–2022 (x64): https://aka.ms/vs/17/release/vc_redist.x64.exe e reinicie o PC.",
            "Extraia novamente o pacote ...-FULL.zip do larp em uma pasta limpa e aponte ela na aba Ajustes.",
        },
        IsCrash: true);

    static Problem NoDevice() => new(
        "O Windows não deixou o jogo criar a placa",
        "O jogo pediu a placa de vídeo e o sistema recusou (0x887E0003).",
        "Normalmente é a pasta D3D12 (D3D12Core.dll) ausente ou corrompida porque faltou extrair o pacote FULL.zip do larp.",
        new[]
        {
            "Feche o JayLu.",
            "Baixe o pacote ...-FULL.zip completo do larp em https://github.com/gamingwithhomie/larp/releases/latest (NÃO o UPDATE.zip nem o Source code) e extraia tudo.",
            "Confira se existe bin\\D3D12\\D3D12Core.dll na pasta do runtime e se o Windows Defender não a removeu.",
        },
        IsCrash: true);

    static Problem AccessViolation() => new(
        "O jogo travou sozinho",
        "Aconteceu um erro de memória dentro do jogo (0xC0000005).",
        "Costuma ser um shader ou uma textura específica da cena, ou driver de vídeo desatualizado.",
        new[]
        {
            "Atualize o driver da placa de vídeo.",
            "Em Ferramentas, apague o cache quando o jogo estiver fechado.",
            "Se continuar sempre no mesmo ponto, tente outro perfil.",
        },
        IsCrash: true);

    static Problem Abort() => new(
        "O jogo se encerrou de propósito",
        "Uma verificação interna do jogo falhou e ele parou (0xC0000409).",
        "Acontece quando falta arquivo do jogo ou quando a resolução escolhida não é aceita.",
        new[]
        {
            "Abra a aba Ajustes e escolha uma resolução da lista (1280 × 720, 1920 × 1080).",
            "Se usar uma resolução fora da lista, volte para uma delas.",
            "Abra de novo.",
        },
        IsCrash: true);

    static Problem Breakpoint() => new(
        "O jogo parou numa verificação",
        "O jogo acionou uma checagem interna (0x80000003).",
        "Quase sempre é arquivo do jogo faltando ou cache de shader com defeito.",
        new[]
        {
            "Em Ferramentas, apague o cache com o jogo fechado.",
            "Confira se a pasta do jogo está completa.",
            "Abra de novo.",
        },
        IsCrash: true);

    static Problem DriverHang() => new(
        "O driver da placa travou",
        "A placa parou de responder e o Windows reiniciou o driver.",
        "Carga alta de shaders com driver antigo, ou sobreposição de outro programa.",
        new[]
        {
            "Atualize o driver da placa.",
            "Feche sobreposições e gravadores.",
            "Abra de novo com um perfil mais leve.",
        },
        IsCrash: true);

    static Problem NoShaders() => new(
        "Faltam os shaders que o jogo usa",
        "A pasta de shaders prontos não foi encontrada.",
        "O runtime ficou sem a pasta bin\\shader-replace (normalmente por usar só o .exe/UPDATE.zip ou apontar a pasta errada).",
        new[]
        {
            "Baixe e extraia o pacote ...-FULL.zip completo do larp em https://github.com/gamingwithhomie/larp/releases/latest.",
            "Na aba Ajustes, aponte a pasta raiz extraída do larp (onde fica a subpasta bin\\ com larp.exe, D3D12\\ e shader-replace\\).",
        },
        IsCrash: true);

    static Problem Pipe() => new(
        "O canal de mensagens do jogo fechou",
        "A camada do jogo perdeu o canal onde escreve as mensagens e parou.",
        "Versões antigas da camada escrevem num canal que fecha quando o programa some.",
        new[]
        {
            "Rode a atualização pelo JayLu para pegar a versão que escreve em arquivo.",
            "Abra de novo.",
        },
        IsCrash: true);

    static Problem Watchdog() => new(
        "O vigia do jogo encerrou a sessão",
        "O jogo tem um vigia de 30 segundos: se um quadro demorar muito, ele fecha.",
        "Acontece na compilação inicial de shaders ou numa cena pesada.",
        new[]
        {
            "Na aba Avançado, ligue Desligar o vigia do jogo.",
            "Espere a barra de carregamento chegar ao fim antes de mexer.",
        },
        IsCrash: true);

    /// <summary>O texto do log que costuma acompanhar a causa.</summary>
    public static string Evidence(string logPath, int lines = 40)
    {
        try
        {
            if (!File.Exists(logPath)) return string.Empty;
            var all = File.ReadAllLines(logPath);
            var tail = all.Skip(Math.Max(0, all.Length - lines));
            var text = string.Join(Environment.NewLine, tail);
            return text.Length > 6000 ? text[^6000..] : text;
        }
        catch (IOException)
        {
            return string.Empty;
        }
    }

    public static string AsText(Problem p, string evidence)
    {
        var sb = new StringBuilder();
        sb.AppendLine(p.Title);
        sb.AppendLine();
        sb.AppendLine("O que aconteceu");
        sb.AppendLine(p.What);
        sb.AppendLine();
        sb.AppendLine("Por quê");
        sb.AppendLine(p.Why);
        sb.AppendLine();
        sb.AppendLine("O que fazer");
        for (int i = 0; i < p.Steps.Count; i++)
            sb.AppendLine($"  {i + 1}. {p.Steps[i]}");
        if (evidence.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Detalhes técnicos (últimas linhas do registro)");
            sb.AppendLine(evidence);
        }
        return sb.ToString();
    }
}
