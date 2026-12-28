# NetoRemote

🇧🇷 **Português** | 🇺🇸 [English](README.en.md)

Pule anúncios, aberturas e avisos nos seus streamings automaticamente — e, se quiser, transforme seu celular em um **mouse e controle remoto completo** para o seu PC com Windows.

Disponível em **Português (padrão)** e **Inglês** (você pode trocar o idioma direto na extensão, na aba **Mais (`+`)** do celular e no painel do PC).

Sem anúncios, sem rastreamento, sem assinaturas e 100% gratuito.

---

## O projeto funciona em 2 partes

Você escolhe como prefere usar:

| Parte | O que faz | Precisa instalar no Windows? |
|---|---|---|
| **Parte 1 — Extensão do navegador** | Pula anúncios, aberturas, resumos, créditos (próximo episódio) e confirma *"Ainda está assistindo?"* sozinha. | **Não** — basta carregar a extensão no Chrome, Brave ou Edge. |
| **Parte 2 — Controle e Mouse Remoto (Opcional)** | Controla o mouse, teclado, volume, vídeos, VLC e desligamento do PC pelo celular (ou por voz via Alexa). | **Sim** — aplicativo leve para Windows 10/11 + conexão segura com Tailscale. |

> Se você só quer pular anúncios e aberturas no navegador, siga apenas a **Parte 1** e ignore o resto.

---

## Parte 1 — Extensão do Navegador (funciona sozinha)

### O que ela faz
- **Pula anúncios** assim que o botão oficial aparece (inclusive no YouTube).
- **Pula aberturas e resumos** com contagem regressiva de 5 segundos e botão **Cancelar** (ou tecla `Esc`).
- **Avança para o próximo episódio** nos créditos (também com 5 segundos para cancelar).
- **Confirma *"Ainda está assistindo?"*** automaticamente para o vídeo não pausar no meio da maratona.
- Cada opção pode ser ligada ou desligada individualmente na janelinha da extensão.

### Sites compatíveis
- **YouTube**
- **Netflix**
- **Prime Video**
- **Disney+**
- **Max (HBO Max)**
- **Crunchyroll**
- Outros sites com player de vídeo compatível (detecção automática de botões comuns em português e inglês).

### Como instalar só a extensão (Chrome, Brave ou Edge)
1. Baixe o arquivo **`NetoRemote-Extensao-v1.0.0.zip`** na aba **Releases** (à direita nesta página) e extraia em uma pasta fixa (por exemplo, em *Documentos*). **Não apague nem mova** essa pasta depois de carregar no navegador.
2. Abra a página de extensões do seu navegador:
   - **Chrome:** `chrome://extensions`
   - **Brave:** `brave://extensions`
   - **Edge:** `edge://extensions`
3. Ative o **Modo do desenvolvedor** (canto superior direito).
4. Clique em **Carregar sem compactação** e selecione a pasta **`NetoRemote-Extensao`** (a pasta que contém o arquivo `manifest.json`).
5. Pronto! Clique no ícone do **NetoRemote** na barra do navegador para escolher o que quer pular automaticamente.

*(Alternativa: se você baixou o projeto completo em **Code → Download ZIP**, basta selecionar a pasta `extension`.)*

> **Nota sobre anúncios no YouTube:** ao pular um anúncio, o navegador pode exibir uma barra rápida no topo da janela por cerca de 1 segundo. Isso é normal e é o que permite enviar um clique real aceito pelo player do YouTube.

---

## Parte 2 (Opcional) — Mouse e Controle Remoto no Windows

Quer controlar o computador do sofá usando o celular? Essa segunda parte adiciona:
- **Mouse touchpad e teclado** na tela do celular.
- **Controle de mídia e volume** do Windows, das abas do navegador e do **VLC**.
- **Desligamento seguro** com contagem de 30 segundos e opção de cancelar no PC, no celular ou por voz.
- **Comandos de voz com Alexa** (opcional, via Sinric Pro).

### 1. Instalar o programa no Windows
1. Baixe o projeto completo (botão **Code → Download ZIP**) e extraia a pasta no seu computador.
2. Dentro da pasta extraída, dê um duplo clique em `installer\instalar.bat`.
3. O instalador verifica o que precisa (como o .NET 10 e o Tailscale), prepara o programa e coloca o ícone do **NetoRemote** perto do relógio.
4. Para atualizar no futuro sem perder suas configurações, basta rodar o `instalar.bat` de novo.

### 2. Configurar o acesso seguro pelo celular (Tailscale — uma única vez)
O NetoRemote usa o **Tailscale** para criar uma conexão privada e criptografada entre o seu PC e o seu celular, sem abrir portas no roteador.
1. Entre no **Tailscale** no PC e no celular com a **mesma conta**.
2. No painel do Tailscale (`login.tailscale.com`):
   - Ative **MagicDNS** e **HTTPS Certificates**.
   - Em **Machines → seu PC → menu (...)**, ative **Disable key expiry** para o acesso não expirar sozinho.
   - *Dica de privacidade:* use um nome simples para o PC (ex.: `pc-sala`), pois o nome do aparelho aparece em registros públicos de certificados HTTPS.
3. No app do Tailscale no celular, ative **VPN On Demand** (se disponível).
4. Se você ainda não estava conectado no Tailscale quando instalou o NetoRemote, rode `installer\instalar.bat` mais uma vez para finalizar a configuração HTTPS.

> O NetoRemote **nunca** expõe seu PC para a internet pública (funciona apenas na sua rede privada do Tailscale).

### 3. Conectar o celular (atalho na Tela de Início)
1. Clique com o botão direito no ícone do **NetoRemote** perto do relógio → **Parear celular**.
2. Aponte a câmera do celular para o **QR Code** e abra o endereço no navegador (**Safari** no iPhone ou **Chrome** no Android).
3. Adicione a página à **Tela de Início** para usar em tela cheia como aplicativo.
4. Abra o ícone na Tela de Início e digite o **código de 6 dígitos** mostrado no PC. Pronto!

### 4. Conectar a extensão ao controle remoto (opcional)
1. Se instalou o programa do Windows, você também pode carregar a pasta de extensão instalada em `%LOCALAPPDATA%\Programs\NetoRemote\extension` (ou continuar usando a pasta da extensão que já carregou).
2. Na janelinha da extensão, na seção **Controle Remoto (Opcional)**, ligue a chavinha **"Ativar mouse e controle remoto"**.
3. Gere um **código de 6 dígitos** no painel local do NetoRemote, digite na extensão e clique em **"Parear Extensão"**.

### 5. Controlar o VLC (opcional)
1. No VLC, abra **Ferramentas → Preferências** → marque **Todos** (canto inferior esquerdo).
2. Em **Interface → Interfaces principais**, marque **Web**.
3. Em **Interface → Interfaces principais → Lua**, defina uma senha em *Lua HTTP* e salve.
4. **Feche e abra o VLC novamente.**
5. No painel local do NetoRemote, informe a mesma senha e clique em **Testar Conexão VLC**.

### 6. Comandos de voz na Alexa (opcional, via Sinric Pro)
1. No portal [Sinric Pro](https://portal.sinric.pro), crie **1 dispositivo do tipo TV** (ex.: *Computador*).
2. Copie **App Key**, **App Secret** e **Device ID** e cole na seção da Alexa no painel local do NetoRemote.
3. No aplicativo da Alexa, crie rotinas personalizadas como *"próximo episódio"*, *"pular abertura"*, *"pausar série"* ou *"cancelar desligamento"*.

---

## Privacidade e Segurança

- **Tudo roda localmente** no seu computador e no seu navegador.
- **Nenhum dado pessoal é enviado** para servidores externos.
- Tokens e senhas salvos pelo aplicativo no Windows ficam protegidos pela criptografia do próprio Windows (DPAPI) e **nunca** vão para o código.
- Cada celular ou extensão pareada recebe um acesso individual que pode ser revogado a qualquer momento no painel local.

---

## Solução de problemas

- **Celular mostra "Desconectado":** confirme se o Tailscale está ligado no celular, se não há outra VPN ativa ao mesmo tempo e se o PC está ligado (fora da suspensão).
- **Mouse ou teclado não responde em uma janela específica:** essa janela foi aberta como Administrador pelo Windows. O aplicativo avisa na tela do celular. Se precisar controlar janelas administrativas, há uma opção no painel local (desligada por padrão).
- **A extensão não detectou um vídeo após atualizar:** recarregue a extensão na página de extensões do navegador e atualize (`F5`) a aba do vídeo.
- **Desinstalar a Parte 2 (Windows):** execute `installer\desinstalar.ps1` com o PowerShell. Ele remove apenas o NetoRemote e sua configuração no Tailscale.

---

## Limitações conhecidas (comportamento padrão do Windows e celulares)

- Com o PC desligado, suspenso ou na tela de login do Windows, o controle remoto não funciona.
- Na tela de bloqueio e nos avisos de permissão de administrador (UAC) do Windows, o sistema bloqueia mouse e teclado remotos por segurança.
- `Ctrl+Alt+Del` não pode ser enviado remotamente por restrição do Windows.
- Sites de streaming mudam seus botões com frequência — se algum botão parar de ser detectado, as regras de detecção podem ser ajustadas facilmente em `extension/selectors.json`.

---

## Licença

Distribuído sob a licença **MIT**. Veja o arquivo [LICENSE](LICENSE) para mais detalhes.
