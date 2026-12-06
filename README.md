# JayLu

O JayLu é um lançador simples para abrir e configurar jogos de console no PC via camada de compatibilidade. Você escolhe as pastas, pega um perfil recomendado para o seu hardware e clica em **Abrir o jogo**.

## O que você precisa

- Windows 10 ou 11, 64 bits.
- [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) instalado.
- A pasta do JayLu completa (não separe os arquivos nem mova a pasta depois de configurar).

## Como usar

1. Baixe o `.zip` mais recente em **Releases** e extraia para uma pasta fixa (por exemplo, `C:\JayLu`).
2. Dê duplo clique em `JayLu.exe`.
3. Se o Windows avisar que o programa é desconhecido, clique em **Mais informações** → **Executar assim mesmo**.
4. Na primeira vez, abra a aba **Ajustes** e selecione:
   - a **pasta do motor/runtime** (onde ficam `larp.exe` ou `jaylu.exe`, `D3D12\` e `shader-replace\` — pode ser tanto a pasta extraída direto do `.zip` do `larp` quanto uma pasta com subpasta `bin\`);
   - a **pasta do jogo**.
5. Abra a aba **Meu PC** para ver o perfil recomendado para a sua placa de vídeo e aplicar em um clique.
6. Volte para **Jogar**, escolha um perfil na lista da esquerda e clique em **Abrir o jogo**.
7. A primeira abertura demora mais porque os shaders/pipelines são preparados e salvos em disco. Não feche a janela no meio.

## Se travar ou der erro

- **Tela parada no início:** na primeira abertura é normal esperar alguns minutos enquanto o cache é montado.
- **Erro ou crash:** abra a aba **Problemas**. O JayLu lê o log da última execução e explica em português o que aconteceu e o passo a passo para resolver.
- **NVIDIA (erro `0x887A0005`):** abra a aba **Ferramentas** com o jogo fechado e aplique o ajuste de memória de shaders (`1 GiB` para 8 GB de VRAM ou `2 GiB` para 12 GB+).

## Como atualizar o runtime

1. Abra a aba **Atualização**.
2. Clique em **Verificar atualização** para checar commits novos no repositório.
3. Clique em **Atualizar e compilar** para baixar e compilar automaticamente (precisa de `git` e `cargo`/Rust instalados).
4. Se uma versão nova piorar o desempenho, clique em **Voltar à versão anterior**.

## Onde ficam seus arquivos

- **Saves e cache:** dentro da pasta de runtime que você configurou (`data\` e `cache\`). Não apague essa pasta.
- **Perfis:** pasta `profiles\`, ao lado do `JayLu.exe`.
- **Logs de cada abertura:** `profiles\runs\`.

## Compilar do código-fonte

```powershell
dotnet test tests/JayLu.Tests/JayLu.Tests.csproj
dotnet publish src/JayLu/JayLu.csproj -c Release -o dist
```
