# Operator Mod Tool

*English: drag each mod's ZIP into the window to install or update it. The program is in English on non-Portuguese Windows. See `README.txt` in the download.*

Instala, atualiza e remove os mods da equipe para o OPERATOR, sem `.bat`.

## Baixar

O programa vem sem mods. Extraia o ZIP dele, abra o **Operator Mod Tool** e arraste para a janela o ZIP de cada mod que quiser instalar ou atualizar.

- Windows 10 ou 11 e o OPERATOR na Steam.
- Os mods precisam do .NET 6 e do .NET 8, gratuitos, da Microsoft. O programa avisa se faltar e instala pelo winget, se você aceitar.
- Na primeira abertura depois de instalar, o jogo demora alguns minutos e mostra uma janela preta com texto. É normal, não feche.

**Co-op:** todos precisam dos mesmos mods, nas mesmas versões. Compare o "Código dos seus mods", no rodapé do programa: código igual, mesmos mods.

## O que ele faz no seu PC

- Instala os mods dos ZIPs que você arrastar, ou baixa desta página quando a versão estiver publicada aqui.
- Coloca o MelonLoader 0.7.5 e as DLLs em `Mods`, na pasta do jogo. O Brasil EB também troca arquivos do jogo, com cópia dos originais em `_BrasilEB_backup`. Remover devolve os originais.
- Guarda os downloads em `%LOCALAPPDATA%\Operator Mod Tool`.
- Não fica rodando, não inicia com o Windows, não pede senha e não envia dados.

O `.exe` das releases é compilado pelo GitHub a partir deste código. Para conferir: `gh attestation verify OperatorModTool.exe --repo Gb5sZ/Operator-Mod-Tool`.

## Se o antivírus reclamar

O programa ainda não tem assinatura digital paga, então o Windows pode mostrar "O Windows protegeu o seu PC" ou acusar um engano. Não desligue o antivírus. Mande para a equipe o nome da ameaça, que aparece em Segurança do Windows > Histórico de proteção, para reportarmos à [Microsoft](https://www.microsoft.com/wdsi/filesubmission).

## Para a equipe: lançar uma versão

1. Em **Releases > Draft a new release**, crie a tag `mod-versão`. Os mods são `aliados`, `ia`, `strobe`, `ia2` e `brasileb`. Exemplo: `strobe-0.4.0`.
2. Anexe o mesmo ZIP que você já monta, ou só a DLL. Um arquivo só. O ZIP é trocado pelos arquivos que o programa usa.
3. Escreva a novidade em uma frase no texto da release e publique. Uma linha começando com `EN:` aparece para quem usa em inglês.

Em um ou dois minutos o catálogo se atualiza, e quem abrir o programa vê o botão **Atualizar**.

Mod novo: acrescente um item em `catalogo.json`, copiando o de outro mod, com `id`, `nome`, `autor`, `descricao`, `arquivo`, `"versao": "0.0"` e `"partes": []`, e em seguida publique a release dele.

Programa novo: tag `launcher-1.0.1`, sem anexo.

## Créditos e licenças

- Operator Mod Tool e Aliados: GPL-3.0-or-later. O Aliados é baseado no FireteamRoles, de ArchdukePierre (Operator Development Group); o código está em `mods/aliados`.
- Mod de IA, Strobe, Fuzil IA2 e Brasil EB: Joba.
- [MelonLoader](https://github.com/LavaGang/MelonLoader), de Lava Gang (Apache 2.0). [Cpp2IL](https://github.com/SamboyCoding/Cpp2IL), de Sam Byass (MIT), compilado do código oficial.

Projeto não oficial, sem ligação com a VECTOR INTERACTIVE nem com as Forças Armadas do Brasil.
