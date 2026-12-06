# JayLu — guia rápido (leia antes de abrir!)

O **JayLu** é só o launcher — ele **não** vem com o motor `larp` nem com o jogo. Para não ter erro de DLL, siga na ordem:

1. **Instale os 2 pacotes da Microsoft (64 bits / x64):**
   - Visual C++ Redistributable 2015–2022 (x64): https://aka.ms/vs/17/release/vc_redist.x64.exe *(evita erro de `VCRUNTIME140.dll` / `MSVCP140.dll`)*
   - .NET 8 Desktop Runtime (x64): https://dotnet.microsoft.com/en-us/download/dotnet/8.0 *(necessário para o `JayLu.exe` abrir)*
2. **Baixe o `larp` COMPLETO (`...-FULL.zip`):**
   - Em https://github.com/gamingwithhomie/larp/releases/latest baixe o arquivo **`...-FULL.zip`** (NÃO baixe `UPDATE.zip`, NÃO baixe `Source code (zip)`).
   - Extraia o `.zip` inteiro para uma pasta fixa (ex.: `C:\Larp`). Confira se dentro de `C:\Larp\bin\` existem `larp.exe`, `D3D12\D3D12Core.dll`, `shader-replace\`, `dlss\`/`fsr\` e `SDL3.dll`.
3. **Extraia o `.zip` do JayLu** inteiro para outra pasta fixa (ex.: `C:\JayLu`) — **não abra `JayLu.exe` de dentro do `.zip`**.
4. Abra `JayLu.exe` → aba **Ajustes** → selecione a pasta do `larp` (`C:\Larp`) e a pasta do jogo (onde fica `game_scarlett_master.exe`).
5. Na aba **Meu PC**, clique para aplicar a recomendação para sua placa.
6. **Se usar NVIDIA:** abra **Ferramentas** (jogo fechado) e aplique `1 GiB` (8 GB VRAM) ou `2 GiB` (12 GB+).
7. Na aba **Jogar**, escolha o perfil e clique em **Abrir o jogo**.
8. **Na primeira vez demora alguns minutos** preparando o cache de shaders — espere chegar a 100% sem fechar.
9. Se o Windows Defender apagar alguma DLL ou `.exe`, restaure no Histórico de proteção e adicione `C:\Larp` e `C:\JayLu` nas Exclusões.
10. Se travar ou der erro, abra a aba **Problemas** para ver o diagnóstico. Não apague `data\` dentro da pasta do `larp` (lá ficam seus saves).
