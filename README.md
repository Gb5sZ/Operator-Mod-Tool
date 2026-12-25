# Operator Mod Tool

*English: a small installer for OPERATOR (MelonLoader) mods. Drag a mod's ZIP into the window and it is installed. The program is in English on non-Portuguese Windows. See `README.txt` in the download.*

Instala mods do OPERATOR (MelonLoader) a partir do ZIP: arraste para a janela e pronto. Também remove mods e deixa o jogo limpo.

- Vem vazio e não conhece nenhum mod de antemão. A lista mostra só o que você instalou por ele.
- Aceita o ZIP de qualquer mod do MelonLoader, a DLL solta e o pacote Brasil EB.
- Windows 10 ou 11 e o OPERATOR na Steam. Os mods precisam do .NET 6 e do .NET 8, gratuitos; se faltar, o programa oferece instalar pelo winget.
- **Co-op:** todos precisam dos mesmos mods. Compare o "Código dos seus mods" no rodapé.

## O que ele faz no seu PC

- Coloca o MelonLoader 0.7.5 (que vem junto) e os mods na pasta do jogo. O Brasil EB também troca arquivos do jogo, com cópia dos originais em `_BrasilEB_backup`. Remover devolve os originais.
- **Mais > Limpar o jogo** tira todos os mods. As pastas dos mods vão para a Lixeira.
- Não usa a internet, exceto para instalar o .NET. Não fica rodando, não inicia com o Windows e não envia dados.

## Para quem faz mods

Nome e versão saem do `MelonInfo` da DLL. Para mostrar nome e descrição melhores, ponha um `mod.json` no ZIP:

```json
{ "nome": "Meu mod", "nomeEn": "My mod", "versao": "1.0.0", "dll": "MeuMod.dll", "descricao": "O que faz.", "descricaoEn": "What it does." }
```

DLLs em pastas `Plugins` ou `UserLibs` dentro do ZIP vão para as pastas de mesmo nome no jogo.

## Se o antivírus reclamar

O programa não tem assinatura digital, então o Windows pode avisar ou acusar um engano. Não desligue o antivírus. O engano pode ser reportado em [microsoft.com/wdsi/filesubmission](https://www.microsoft.com/wdsi/filesubmission).

## Créditos e licenças

- Operator Mod Tool e Aliados: GPL-3.0-or-later. O Aliados é baseado no FireteamRoles, de ArchdukePierre (Operator Development Group); o código está em `mods/aliados`.
- [MelonLoader](https://github.com/LavaGang/MelonLoader), de Lava Gang (Apache 2.0). [Cpp2IL](https://github.com/SamboyCoding/Cpp2IL), de Sam Byass (MIT).

Projeto não oficial, sem ligação com a VECTOR INTERACTIVE.
