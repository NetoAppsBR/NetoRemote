<div align="center">

# NetoRemote

**Pule anúncios, aberturas, créditos e avisos nos seus streamings sozinho — e, se quiser, transforme seu celular em um mouse e controle remoto completo para o seu PC com Windows.**

🇧🇷 **Português** | 🇺🇸 [English](README.en.md)

[![Versão](https://img.shields.io/github/v/release/NetoAppsBR/NetoRemote?style=for-the-badge&label=vers%C3%A3o&color=2563eb)](../../releases/latest)
[![Navegadores](https://img.shields.io/badge/Chrome_·_Brave_·_Edge-Extens%C3%A3o-38bdf8?style=for-the-badge)](../../releases/latest)
[![Plataforma](https://img.shields.io/badge/Windows_10%2F11-64--bit-0078D6?style=for-the-badge&logo=windows&logoColor=white)](../../releases/latest)
[![Licença](https://img.shields.io/badge/licen%C3%A7a-MIT-16a34a?style=for-the-badge)](LICENSE)

[Download](#-download) • [2 Partes](#-o-projeto-funciona-em-2-partes) • [Recursos](#-recursos) • [História](#-por-que-eu-criei-o-netoremote) • [Como usar](#-parte-1--extensão-do-navegador-funciona-sozinha) • [Dúvidas](#-dúvidas-comuns) • [Site](https://netoappsbr.github.io/NetoRemote/)

<br>

<img src="docs/preview-extensao.png" alt="Extensão NetoRemote no navegador" width="340">

&nbsp;&nbsp;&nbsp;

<img src="docs/preview-celular.png" alt="Controle remoto NetoRemote no celular" width="300">

</div>

---

Disponível em **Português (padrão)** e **Inglês** (você pode trocar o idioma a qualquer momento direto na extensão, na aba **Mais (`+`)** do celular e no painel local do PC).

Sem anúncios, sem rastreamento, sem assinaturas e 100% gratuito.

## 🧩 O projeto funciona em 2 partes

Você escolhe como prefere usar:

| Parte | O que faz | Precisa instalar no Windows? |
| :--- | :--- | :--- |
| **Parte 1 — Extensão do navegador** | Pula anúncios, aberturas, resumos, créditos (próximo episódio) e confirma *"Ainda está assistindo?"* sozinha. | **Não** — basta carregar a extensão no Chrome, Brave ou Edge. |
| **Parte 2 — Mouse e Controle Remoto (Opcional)** | Controla mouse, touchpad, Air Mouse, teclado, volume, mídia, VLC, desligamento seguro e comandos de voz na Alexa pelo celular. | **Sim** — aplicativo leve para Windows 10/11 + conexão privada via Tailscale HTTPS. |

> Se você só quer pular anúncios e aberturas no navegador, siga apenas a **Parte 1** e ignore o resto.

---

## ✨ Recursos

- **4 chavinhas independentes de pulo automático:** ligue só o que quiser na janelinha da extensão — pular anúncios, pular abertura/resumo, próximo episódio nos créditos e confirmar *"Ainda está assistindo?"*.
- **Contagem de 5 segundos com botão Cancelar (`Esc`):** antes de pular abertura ou avançar nos créditos, o NetoRemote dá 5 segundos para você cancelar se quiser assistir.
- **Português e Inglês integrados:** troque entre **PT / EN** a qualquer hora direto na extensão, no app do celular (aba **Mais `+`**) e no painel local do PC.
- **Compatível com os principais streamings:** YouTube, Netflix, Prime Video, Disney+, Max (HBO Max), Crunchyroll e outros sites com player de vídeo compatível (em português e inglês).
- **Touchpad, rolagem lateral e Air Mouse (Parte 2):** mova o cursor com o dedo, role páginas com suavidade na faixa lateral direita ou incline o celular para guiar o ponteiro.
- **Teclado ao vivo e modo Rascunho (Parte 2):** digite direto no PC ou monte textos maiores antes de enviar, com setas, `Enter`, `Esc`, `F1–F12` e atalhos rápidos (`Alt+Tab`, `Ctrl+C/V`, `Win+D`, `Alt+F4`).
- **Roteamento inteligente de mídia e VLC (Parte 2):** prioriza o player em foco — se o VLC estiver na frente, os comandos de mídia e ±10s vão direto para ele em vez de abas em segundo plano.
- **Atalhos, Macros, Apresentações e Área de Transferência (Parte 2):** abra sites ou programas cadastrados, dispare sequências em 1 toque, controle slides e envie ou busque textos do PC.
- **Energia segura no PC (Parte 2):** bloqueie, suspenda, reinicie ou desligue do sofá — sempre com contagem de 30 segundos e botão **Cancelar** no PC, no celular ou por voz.
- **Controle por voz na Alexa opcional (Parte 2):** desligado por padrão; usa **Sinric Pro** para comandos como volume, mudo, pausar, pular abertura, próximo episódio ou cancelar desligamento.
- **100% local e privado:** sem servidores externos, sem telemetria, sem abrir portas no roteador e **nunca** expõe seu PC na internet pública (nunca usa Tailscale Funnel).

---

## 💬 Por que eu criei o NetoRemote

Oi, eu sou o Neto. Criei o NetoRemote porque eu queria assistir filmes, séries e vídeos no PC deitado no sofá, sem precisar levantar toda hora para pular anúncio, pular abertura ou mexer no mouse e no volume — e sem pagar assinatura nem encher o computador de programas pesados. Eu cuido da ideia, das decisões e dos testes no meu próprio PC e celular, e desenvolvi o código com a ajuda de ferramentas de IA. Se algo não funcionar ou se algum streaming mudar um botão, [conte para mim](../../issues) — vou tentar melhorar.

---

## 📥 Download

Baixe a versão mais recente na aba **[Releases](../../releases/latest)**:

| Pacote | Arquivo | Indicado para |
| :--- | :--- | :--- |
| **Parte 1 — Só a Extensão (.zip)** | `NetoRemote-Extensao-v1.0.0.zip` | Quem quer apenas pular anúncios, aberturas e créditos no Chrome, Brave ou Edge |
| **Parte 2 — Projeto Completo / Windows (.zip)** | Código / ZIP do Release | Quem quer também mouse touchpad, teclado, VLC e Alexa no Windows 10/11 |

### Conferindo a integridade do arquivo (SHA-256)
Todo Release acompanha o arquivo `SHA256SUMS.txt`. Para conferir no PowerShell:

```powershell
Get-FileHash .\NetoRemote-Extensao-v1.0.0.zip -Algorithm SHA256
```

Compare o código exibido com o `SHA256SUMS.txt` da página **[Releases](../../releases/latest)**.

> **Aviso do Windows SmartScreen (Parte 2):** baixe o NetoRemote apenas da página oficial **[Releases](../../releases/latest)** e confira o **SHA-256** antes de rodar. Por ser um projeto gratuito e independente sem certificado pago de assinatura, o Windows pode exibir um aviso na primeira execução.

---

## 🚀 Parte 1 — Extensão do Navegador (funciona sozinha)

### Sites compatíveis
- **YouTube**
- **Netflix**
- **Prime Video**
- **Disney+**
- **Max (HBO Max)**
- **Crunchyroll**
- Outros sites com player de vídeo compatível (detecção automática de botões comuns em português e inglês).

### Como instalar só a extensão (Chrome, Brave ou Edge)
1. Baixe o arquivo **`NetoRemote-Extensao-v1.0.0.zip`** na aba **[Releases](../../releases/latest)** e extraia em uma pasta fixa (por exemplo, dentro de *Documentos*). **Não apague nem mova** essa pasta depois de carregar no navegador.
2. Abra a página de extensões do seu navegador:
   - **Chrome:** `chrome://extensions`
   - **Brave:** `brave://extensions`
   - **Edge:** `edge://extensions`
3. Ative o **Modo do desenvolvedor** (canto superior direito).
4. Clique em **Carregar sem compactação** e selecione a pasta **`NetoRemote-Extensao`** (a pasta que contém o arquivo `manifest.json`).
5. Pronto! Clique no ícone do **NetoRemote** na barra do navegador para escolher o idioma (**PT / EN**) e o que deseja pular automaticamente.

*(Alternativa: se você baixou o projeto completo em **Code → Download ZIP**, basta selecionar a pasta `extension`.)*

> **Nota sobre anúncios no YouTube:** ao pular um anúncio, o navegador pode exibir uma barra rápida no topo da janela por cerca de 1 segundo. Isso é normal e é o que permite enviar um clique real aceito pelo player do YouTube.

---

## 📱 Parte 2 (Opcional) — Mouse e Controle Remoto no Windows

### 1. Instalar o programa no Windows
1. Baixe o projeto completo (**Code → Download ZIP** ou pela aba Releases) e extraia no seu computador.
2. Dentro da pasta extraída, dê um duplo clique em `installer\instalar.bat`.
3. O instalador verifica o que precisa (como o .NET 10 e o Tailscale), prepara o programa e coloca o ícone do **NetoRemote** perto do relógio.
4. Para atualizar no futuro sem perder suas configurações, basta rodar o `instalar.bat` de novo.

### 2. Configurar o acesso privado pelo celular (Tailscale — uma única vez)
O NetoRemote usa o **Tailscale** para criar uma conexão privada e criptografada entre o seu PC e o seu celular, sem abrir portas no roteador.
1. Entre no **Tailscale** no PC e no celular com a **mesma conta**.
2. No painel do Tailscale (`login.tailscale.com`):
   - Ative **MagicDNS** e **HTTPS Certificates**.
   - Em **Machines → seu PC → menu (...)**, ative **Disable key expiry** para o acesso não expirar sozinho.
   - *Dica de privacidade:* use um nome neutro para o PC (ex.: `pc-sala`), pois o nome do aparelho aparece em registros públicos de certificados HTTPS.
3. No app do Tailscale no celular, ative **VPN On Demand** (se disponível).
4. Se você ainda não estava conectado no Tailscale quando instalou o NetoRemote, rode `installer\instalar.bat` mais uma vez para finalizar a configuração HTTPS.

> O NetoRemote **nunca** expõe seu PC para a internet pública (funciona apenas na sua rede privada do Tailscale).

### 3. Conectar o celular (atalho na Tela de Início)
1. Clique com o botão direito no ícone do **NetoRemote** perto do relógio → **Parear celular**.
2. Aponte a câmera do celular para o **QR Code** e abra no navegador (**Safari** no iPhone ou **Chrome** no Android).
3. Toque em **Compartilhar → Adicionar à Tela de Início** para usar em tela cheia como aplicativo.
4. Abra o ícone **NetoRemote** na Tela de Início e digite o **código de 6 dígitos** mostrado no PC. Pronto!

### 4. Conectar a extensão ao controle remoto (opcional)
1. Se instalou o programa do Windows, você também pode carregar a pasta de extensão instalada em `%LOCALAPPDATA%\Programs\NetoRemote\extension` (ou continuar usando a pasta da extensão que já carregou).
2. Na janelinha da extensão, na seção **Controle Remoto (Opcional)**, ligue a chavinha **"Ativar mouse e controle remoto"**.
3. Gere um **código de 6 dígitos** no painel local do NetoRemote, digite na extensão e clique em **"Parear Extensão"**.

### 5. Controlar o VLC Media Player (opcional)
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

## 🔒 Privacidade, Segurança e Limitações Conhecidas

- **Tudo roda localmente** no seu computador e no seu navegador — nenhum dado pessoal é enviado para servidores externos.
- Senhas e tokens salvos pelo aplicativo no Windows ficam protegidos pela criptografia do próprio Windows (**DPAPI**) e nunca vão para o código.
- Cada celular ou extensão pareada recebe um acesso individual que pode ser revogado em 1 clique no painel local.
- **Limitações padrão do Windows e celulares:** o controle remoto não funciona com o PC desligado, suspenso ou na tela de login; o Windows bloqueia comandos remotos na tela de bloqueio, nas confirmações de administrador (UAC) e em `Ctrl+Alt+Del`. Janelas abertas como Administrador bloqueiam comandos por padrão (o celular avisa na tela, e há uma opção desligada por padrão no painel local).

---

## ❓ Dúvidas Comuns

<details>
<summary><b>Preciso instalar o programa no Windows se só quero pular anúncios e aberturas?</b></summary>

Não. A **Parte 1 (extensão do navegador)** funciona 100% sozinha no Chrome, Brave e Edge. A chavinha do controle remoto já vem desligada por padrão.

</details>

<details>
<summary><b>Por que aparece uma barra rápida no topo do navegador ao pular anúncio no YouTube?</b></summary>

É um aviso automático do próprio navegador quando a extensão envia um clique real aceito pelo player do YouTube. Ele aparece por cerca de 1 segundo apenas para clicar no botão oficial e fecha logo em seguida.

</details>

<details>
<summary><b>Funciona no iPhone e no Android? Precisa baixar na App Store ou Play Store?</b></summary>

Sim, funciona no iPhone (Safari) e no Android (Chrome) em tela cheia pela Tela de Início — sem precisar baixar em loja de aplicativos. Basta ler o QR Code no painel do PC e tocar em **Adicionar à Tela de Início**.

</details>

<details>
<summary><b>O NetoRemote expõe meu computador para a internet?</b></summary>

Não. A Parte 2 usa o **Tailscale Serve** (HTTPS privado apenas dentro da sua rede pessoal do Tailscale), sem abrir portas no roteador e sem nunca usar Tailscale Funnel. Só aparelhos na sua conta privada e pareados por código único conseguem conectar.

</details>

<details>
<summary><b>Um site de streaming parou de pular abertura ou próximo episódio. O que fazer?</b></summary>

Primeiro, recarregue a extensão na página de extensões do navegador e atualize (`F5`) a aba do vídeo. Sites de streaming mudam os botões de tempos em tempos — se algum site mudou, avise em **[Relatar problema](../../issues/new/choose)** ou ajuste as regras de detecção em `extension/selectors.json`.

</details>

<details>
<summary><b>Como desinstalar completamente?</b></summary>

- **Parte 1 (Extensão):** remova na página de extensões do navegador e apague a pasta extraída.
- **Parte 2 (Windows):** execute `installer\desinstalar.ps1` com o PowerShell. Ele remove apenas o NetoRemote e sua configuração no Tailscale.

</details>

---

## ❤️ Apoie o projeto

O **NetoRemote** é gratuito, de código aberto e mantido de forma independente. Se ele te ajudou, deixar uma **Estrela ⭐** no topo desta página ajuda demais!

Se quiser apoiar via **Pix**, clique no botão de copiar à direita:
```text
969c9844-a6cc-426d-a8fd-e718f8aabb32
```

Conheça também meu outro projeto gratuito para Windows: **[NetoRGB](https://netoappsbr.github.io/NetoRGB/)** — controle simples e unificado dos LEDs RGB do PC.

---

## 📄 Licença e Aviso Legal

- **Licença:** distribuído sob a licença **MIT**. Veja [`LICENSE`](LICENSE) para mais detalhes.
- **Segurança:** para relatar um problema de segurança em privado, veja [`SECURITY.md`](SECURITY.md).
- **Aviso:** fornecido **"no estado em que se encontra", sem garantia de qualquer tipo e por sua conta e risco**.
- **Não afiliação:** o NetoRemote é um projeto independente e **não é afiliado, patrocinado nem endossado por** YouTube, Google, Netflix, Amazon/Prime Video/Alexa, Disney+, Max, Crunchyroll, Tailscale, VideoLAN (VLC) ou Sinric Pro.
