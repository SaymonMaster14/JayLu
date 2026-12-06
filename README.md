# JayLu

O **JayLu** é **apenas o lançador (launcher)** com interface gráfica para configurar e abrir o jogo no PC usando a camada de compatibilidade **larp**.

> **IMPORTANTE — LEIA ANTES DE TUDO:**
> O **JayLu** **NÃO** vem com o jogo **NEM** com o motor `larp` (`larp.exe`, `D3D12Core.dll`, `shader-replace`, `dlss`, `fsr`, `SDL3.dll`).
> **Quase todo erro de DLL ao abrir o jogo acontece porque faltou baixar o pacote `...-FULL.zip` do `larp` ou instalar o Visual C++ Redistributable (x64).**

---

## Passo a passo completo (do zero até jogar)

Você precisa ter **3 coisas separadas** no seu PC:
1. **Os 2 pacotes obrigatórios da Microsoft (x64)** instalados no Windows.
2. **O pacote `FULL.zip` do `larp`** (é dele que vêm o `larp.exe` e TODAS as DLLs obrigatórias).
3. **O JayLu** + **a sua pasta do jogo** (`game_scarlett_master.exe` + arquivos `.rpf`).

### Passo 1 — Instale os 2 pacotes da Microsoft (evita 90% dos erros de DLL)

Baixe e instale **ambos** (versão **x64**) e **reinicie o PC** se pedir:

1. **[Microsoft Visual C++ Redistributable 2015–2022 (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe)**
   - **Obrigatório para o jogo abrir.** Sem ele dá erro de **`VCRUNTIME140.dll`** ou **`MSVCP140.dll` não encontrado** (ou código `0xC0000135` / `0xC000007B`).
2. **[.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)** *(clique em **.NET Desktop Runtime 8.x — Windows x64**)*
   - **Obrigatório para o `JayLu.exe` abrir.**

---

### Passo 2 — Baixe e extraia o `larp` COMPLETO (`...-FULL.zip`)

1. Abra a página de Releases do `larp`: **[github.com/gamingwithhomie/larp/releases/latest](https://github.com/gamingwithhomie/larp/releases/latest)**
2. Em **Assets**, baixe o arquivo que termina com **`-FULL.zip`** para a sua placa de vídeo (por exemplo, `larp-...-windows-nvidia-FULL.zip`, ou o release `-amd` se sua placa for AMD Radeon).
3. **Extraia o `.zip` inteiro** para uma pasta fixa e simples (exemplo: `C:\Larp`).
   - Botão direito no `.zip` → **Extrair Tudo...** → escolha `C:\Larp`.

> **O QUE NÃO BAIXAR (erros clássicos):**
> - **NÃO** clique no botão verde `Code → Download ZIP` nem baixe `Source code (zip)` — isso é só código-fonte em Rust, **não tem `.exe` nem DLL nenhuma**.
> - **NÃO** baixe `...-UPDATE.zip` na primeira instalação — o `UPDATE.zip` só troca o `.exe` e **não traz `D3D12Core.dll`, `dlss`, `fsr`, `SDL3.dll` nem `shader-replace`**.
> - **NÃO** coloque só o `larp.exe` solto numa pasta vazia.

#### Confira se a pasta do `larp` ficou certa antes de continuar

Dentro da pasta `C:\Larp\bin\` **TEM** que existir tudo isso:

```text
C:\Larp\
└── bin\
    ├── larp.exe                <-- executável do motor (ou jaylu.exe)
    ├── SDL3.dll                <-- controles DualSense / DualShock 4
    ├── D3D12\
    │   └── D3D12Core.dll       <-- DirectX 12 Agility SDK (OBRIGATÓRIO)
    ├── shader-replace\         <-- shaders prontos (OBRIGATÓRIO, dezenas de arquivos .dxil)
    ├── dlss\                   <-- nvngx_dlss.dll e nvngx_dlssg.dll (placas NVIDIA)
    └── fsr\                    <-- DLLs do FSR (placas AMD / genérico)
```

Se estiver faltando `D3D12\D3D12Core.dll`, `shader-replace\` ou `dlss\`, você **não** baixou o **`...-FULL.zip`** (ou o Windows Defender apagou os arquivos — veja a seção de erros abaixo).

---

### Passo 3 — Baixe e extraia o JayLu

1. Baixe o `JayLu-...-win-x64.zip` mais recente em **[Releases](https://github.com/SaymonMaster14/JayLu/releases/latest)**.
2. **Extraia TODOS os arquivos** do `.zip` para uma pasta fixa (exemplo: `C:\JayLu`).
   - **NÃO** dê duplo clique em `JayLu.exe` de dentro do WinRAR / 7-Zip / pasta compactada do Windows! Sem extrair, o Windows não encontra `JayLu.dll` e `System.Management.dll`.
3. Abra `C:\JayLu\JayLu.exe`.
   - Se aparecer a tela azul do Windows SmartScreen, clique em **Mais informações** → **Executar assim mesmo**.

---

### Passo 4 — Configure e abra o jogo

1. Na aba **Ajustes**, selecione as duas pastas:
   - **Pasta do motor/runtime:** aponte para `C:\Larp` *(onde está a subpasta `bin\` com `larp.exe`, `D3D12\` e `shader-replace\`)*.
   - **Pasta do jogo:** aponte para a pasta onde está **`game_scarlett_master.exe`** junto dos arquivos `.rpf` (`appdata0.rpf`, `common.rpf`, etc.).
2. Na aba **Meu PC**, clique para aplicar a recomendação automática para a sua placa de vídeo.
3. **Se sua placa for NVIDIA (obrigatório):** abra a aba **Ferramentas** (com o jogo fechado) e aplique o ajuste de memória de shaders (`1 GiB` para placas de 8 GB de VRAM ou `2 GiB` para 12 GB+). Sem isso o jogo fecha após o carregamento com erro `0x887A0005`.
4. **Se você usa notebook ou PC com vídeo integrado:** vá em **Configurações do Windows → Sistema → Tela → Elementos gráficos**, adicione `C:\Larp\bin\larp.exe` (e `jaylu.exe` se existir) e marque **Alto desempenho** (sua placa dedicada).
5. Volte para a aba **Jogar**, escolha seu perfil na esquerda e clique em **Abrir o jogo**.
6. **Na primeira vez demora alguns minutos** preparando os shaders/pipelines — os controles ficam travados de propósito até a barra no topo chegar a 100%. **Não feche o jogo no meio.**

---

## Erros de DLL e travamentos no início — tabela rápida

| Erro / Sintoma | Causa real | Como resolver |
|---|---|---|
| **`VCRUNTIME140.dll` ou `MSVCP140.dll` não encontrado** (ou saída `0xC0000135` / `0xC000007B`) | Falta o Visual C++ Redistributable 64 bits no Windows | Instale o **[vc_redist.x64.exe](https://aka.ms/vs/17/release/vc_redist.x64.exe)** (x64, não x86) e reinicie o PC. |
| **Falta `D3D12Core.dll` / erro `0x887E0003`** | Baixou só o `.exe` ou `UPDATE.zip` em vez do `FULL.zip` do `larp` (ou antivírus apagou) | Baixe o **`...-FULL.zip`** em [Releases do larp](https://github.com/gamingwithhomie/larp/releases/latest) e extraia completo. |
| **`no replacement shaders` / falta `shader-replace`** | Não baixou o `FULL.zip` do `larp` ou apontou a pasta errada nos Ajustes | Extraia o **`...-FULL.zip`** completo e aponte a pasta raiz (`C:\Larp`) na aba **Ajustes**. |
| **Falta `nvngx_dlss.dll`, `nvngx_dlssg.dll` ou `SDL3.dll`** | Pacote incompleto ou Windows Defender colocou em quarentena | Extraia novamente o **`...-FULL.zip`** do `larp` e adicione `C:\Larp` nas exclusões do Windows Defender. |
| **`JayLu.exe` não abre ou pede `.NET` / `JayLu.dll` / `System.Management.dll`** | Abriu direto dentro do `.zip` sem extrair, ou falta .NET 8 Desktop Runtime x64 | Clique com botão direito → **Extrair Tudo** numa pasta fixa e instale o **[.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)**. |
| **Windows Defender apagou `larp.exe` ou alguma DLL** | Falso positivo comum em camadas de compatibilidade não assinadas | Abra **Segurança do Windows → Proteção contra vírus e ameaças → Histórico de proteção**, restaure o arquivo e adicione `C:\Larp` e `C:\JayLu` em **Exclusões**. |
| **Erro `0x887A0005` logo após o carregamento (NVIDIA)** | Limite padrão de 512 MB do shader heap da NVIDIA | Abra a aba **Ferramentas** com o jogo fechado e aplique `1 GiB` (8 GB VRAM) ou `2 GiB` (12 GB+). |
| **Tela parada ou controle não responde no menu inicial** | Shaders ainda compilando na primeira abertura | Espere o contador no topo chegar a 100% (não feche a janela). |

Se continuar dando erro, abra a aba **Problemas** no JayLu: ela lê o último log e explica o que aconteceu.

---

## Como atualizar o motor (`larp`) pelo JayLu

1. **Só use depois de já ter a pasta `C:\Larp` completa do `FULL.zip` funcionando** (a atualização compila o `.exe` e os shaders, mas **não** baixa `D3D12Core.dll`, `dlss\` ou `SDL3.dll`).
2. Abra a aba **Atualização** → clique em **Verificar atualização** → **Atualizar e compilar** *(precisa de `git` e `cargo`/Rust instalados no PC)*.
3. Se uma versão nova piorar o desempenho, clique em **Voltar à versão anterior**.

---

## Onde ficam seus arquivos

- **Saves e cache:** dentro da pasta do `larp` que você configurou (`C:\Larp\data\` e `C:\Larp\cache\`). **Não apague `data\`** (lá ficam seus saves).
- **Perfis:** pasta `profiles\`, ao lado do `JayLu.exe`.
- **Logs de cada abertura:** `profiles\runs\`.

## Compilar o JayLu do código-fonte

```powershell
dotnet test tests/JayLu.Tests/JayLu.Tests.csproj
dotnet publish src/JayLu/JayLu.csproj -c Release -o dist
```
