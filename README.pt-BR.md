<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/wordmark-dark.svg">
    <img src="assets/wordmark.svg" alt="MFR TweakSafe" width="520">
  </picture>
</p>

<p align="center">
  <b>Um painel de ajustes para Windows 10/11 em que toda chave pode ser desligada de volta.</b><br>
  Backup antes de cada mudança · Desfazer em 1 clique · sem "zona avançada" perigosa · código aberto (MIT)
</p>

<p align="center">
  <a href="README.md">English</a> ·
  <a href="docs/TWEAKS.md">Todos os ajustes em detalhe</a> ·
  <a href="../../releases/latest">Baixar</a>
</p>

---

A maioria dos "debloaters" assusta: roda um script, muda centenas de coisas e não tem volta. O **MFR TweakSafe** faz o contrário:

- **Ligar uma chave não muda nada na hora.** Você escolhe os ajustes e *Revisar e aplicar* mostra cada valor do Registro que vai mudar, com o valor atual e o novo (uma simulação).
- **Um backup é salvo antes de qualquer escrita**, em JSON e em um arquivo `.reg` que você restaura com dois cliques, mesmo sem o app.
- **Desfazer é 1 clique**: logo depois de aplicar, no *Histórico* para qualquer mudança antiga, ou em *Restaurar tudo ao original*.
- **Se o Windows recusar uma única escrita, tudo é revertido**: nada fica pela metade.
- **Ponto de restauração do Windows** opcional antes de aplicar.
- **Atualização com 1 clique**: quando sai uma versão nova, o botão *Atualizar agora* baixa, confere o SHA-256 com o `SHA256SUMS.txt` da versão e reabre o app. É a única conexão que o app faz (só consulta os Releases do GitHub, sem enviar dados do PC) e pode ser desligada em Sobre.

## Capturas de tela

| | |
|---|---|
| ![Escolha os ajustes: nada muda ainda](https://github.com/Mafar97/MF-tweaksafe/blob/screenshots/pt-BR/04-recommended-selected.png?raw=true) | ![Ajustes Moderados sempre dizem o que você perde](https://github.com/Mafar97/MF-tweaksafe/blob/screenshots/pt-BR/03b-gaming-moderate.png?raw=true) |
| *Escolha os ajustes: nada muda ainda* | *Ajustes Moderados sempre dizem o que você perde* |

![Revise cada valor do Registro antes de aplicar](https://github.com/Mafar97/MF-tweaksafe/blob/screenshots/pt-BR/05-review.png?raw=true)

*Revise cada valor do Registro antes de aplicar*

<sub>Tiradas automaticamente pelo CI em um Windows 11 limpo (tools/screenshots).</sub>

## O que ele nunca mexe

Isso está no código ([`SafetyGuard.cs`](src/TweakSafe.Core/Safety/SafetyGuard.cs)), é verificado ao carregar os ajustes *e* antes de cada escrita, e tem testes:

- Microsoft Defender / Segurança do Windows, SmartScreen, UAC
- Windows Update e Otimização de Entrega
- Firewall, BitLocker, Restauração do Sistema, Isolamento de núcleo
- Nada em `HKLM\SYSTEM` (drivers, serviços, inicialização)
- Apps instalados e a Microsoft Store (**não remove** nenhum app, nem o Edge)
- Associações de arquivo, programas de inicialização, Winlogon
- Sem "limpador de Registro", sem desligar serviços, sem apagar tarefas agendadas e sem telemetria própria.

## Só dois níveis de risco

| Nível | O que significa |
|---|---|
| ✅ **Seguro** | Muda uma opção que o próprio Windows oferece. Nada quebra. |
| ⚠️ **Moderado** | Seguro para o sistema, mas desliga algo de que você pode sentir falta. **O motivo aparece sempre no cartão** antes de aplicar, por exemplo *"A digitação por voz (Win+H) para de funcionar."* |

Não existe nível "Avançado". Se um ajuste pode quebrar algo, ele não entra.

## Baixar

Baixe `MFRTweakSafe-<versão>-win-x64.exe` em [Releases](../../releases/latest), confira o hash com `Get-FileHash` contra o `SHA256SUMS.txt` e execute. Ele pede administrador porque alguns ajustes valem para o PC todo (`HKLM`) e para criar o ponto de restauração. O `.exe` ainda não é assinado, então o SmartScreen pode avisar ("Mais informações → Executar assim mesmo").

Backups ficam em `%LOCALAPPDATA%\MFR TweakSafe\snapshots\`.

Idiomas: Português (padrão), English, Español, 日本語 e Tagalog.

Para contribuir, veja o [README em inglês](README.md#for-contributors) e [docs/ADDING_A_TWEAK.md](docs/ADDING_A_TWEAK.md).
