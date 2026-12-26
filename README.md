# Operator Mod Tool

[![Operator Mod Tool](imagens/capa.png)](https://www.nexusmods.com/operator/mods/322)

**Versão atual: 1.1.1. [Baixar no Nexus Mods](https://www.nexusmods.com/operator/mods/322)** · [English](#english)

Instala mods de OPERATOR feitos para o MelonLoader. Arraste o ZIP do mod para a janela e pronto: ele instala o mod e o MelonLoader. Também atualiza, remove e deixa o jogo limpo. Vem vazio: baixe cada mod separado.

## Como usar

1. Baixe o Operator Mod Tool e extraia o ZIP dele inteiro para uma pasta. Só o `.exe` não funciona.
2. Feche o OPERATOR e abra o programa.
3. Arraste o ZIP de cada mod para a janela. **Os mods não precisam ser extraídos.**
4. Abra o jogo. A primeira vez demora mais, precisa de internet e mostra uma janela preta. Não feche.

Precisa de Windows 10 ou 11, do OPERATOR na Steam e do .NET 6 e 8, gratuitos. Se o .NET faltar, o programa avisa e oferece instalar.

## Multiplayer: todos com o mesmo código

**O código dos mods tem que ser igual para todos da sala.** Ele aparece no rodapé, em "Código dos seus mods". Se estiver diferente, alguém tem um mod a mais, a menos ou em outra versão.

## O que ele faz no seu PC

- Coloca o MelonLoader 0.7.5, que vem no download, e os mods na pasta do jogo. O pacote Brasil EB também troca arquivos do jogo, com cópia dos originais em `_BrasilEB_backup`. Remover devolve os originais.
- **Mais > Limpar o jogo** tira todos os mods e o MelonLoader. As pastas dos mods vão para a Lixeira. Seus saves ficam.
- O programa só usa a internet para instalar o .NET, se você aceitar. Não envia dados, não inicia com o Windows e não fica rodando.

## Se der problema

- **BepInEx:** não funciona junto. Se ele estiver na pasta do jogo, o programa não altera nada.
- **"O Windows protegeu o computador":** aparece porque o programa não tem assinatura digital. Só continue se baixou do link acima.
- **O antivírus acusou uma ameaça:** não desligue o antivírus. Um engano pode ser reportado em [microsoft.com/wdsi/filesubmission](https://www.microsoft.com/wdsi/filesubmission).
- **Erro 0x800711C7:** quase sempre é o Controle Inteligente de Aplicativos do Windows 11, que barra arquivos sem assinatura e não permite liberar um programa só. Desligar reduz a proteção do PC inteiro e pode ser difícil de desfazer, então a escolha é sua. Em PC de empresa ou escola, fale com o responsável.
- **Outro erro:** abra uma [issue](https://github.com/Gb5sZ/Operator-Mod-Tool/issues) com um print e o arquivo `MelonLoader\Latest.log`, da pasta do jogo.

## Para quem faz mods

Nome e versão saem do `MelonInfo` da DLL. Para mostrar nome e descrição melhores, ponha um `mod.json` no ZIP:

```json
{ "nome": "Meu mod", "nomeEn": "My mod", "versao": "1.0.0", "dll": "MeuMod.dll", "descricao": "O que faz.", "descricaoEn": "What it does." }
```

DLLs em pastas `Plugins` ou `UserLibs` dentro do ZIP vão para as pastas de mesmo nome no jogo. DLL solta também é aceita.

## English

**[Download 1.1.1 from Nexus Mods](https://www.nexusmods.com/operator/mods/322).** An installer for OPERATOR mods made for MelonLoader. The program runs in English on any non-Portuguese Windows.

1. Extract the whole Operator Mod Tool ZIP to a folder. The `.exe` alone will not work.
2. Close OPERATOR and open the program.
3. Drag each mod's ZIP into the window. **Do not extract the mods.** MelonLoader is installed with your first mod.
4. Open the game. The first launch takes longer, needs internet and shows a black window. Do not close it.

**Multiplayer:** everyone in the room needs the same mod code, shown at the bottom of the window. It does not work together with BepInEx. More help in [README.txt](pacote/README.txt).

## Building / Compilar

On Windows, with the .NET SDK installed / No Windows, com o SDK do .NET:

```
git clone https://github.com/Gb5sZ/Operator-Mod-Tool
cd Operator-Mod-Tool
dotnet build launcher/OperatorModTool.csproj -c Release -o saida
```

The result is `saida/OperatorModTool.exe` (.NET Framework 4.8). The download ships it as `Operator Mod Tool.exe`, next to the `carregador` folder. / O resultado é `saida/OperatorModTool.exe`. No download ele se chama `Operator Mod Tool.exe` e fica ao lado da pasta `carregador`, que tem:

| Arquivo | Origem | SHA-256 |
|---|---|---|
| `MelonLoader.x64.zip` | [MelonLoader 0.7.5](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5), oficial, sem mudança | `d9907a43f57b8301e5564273e06c143b2acff10df1dfa3722f07ef7ad628e9fc` |
| `gerador-cpp2il.zip` | [Cpp2IL](https://github.com/SamboyCoding/Cpp2IL/commit/aa09dc95ed7f4857b4e59b25835480bb63081cf6), compilado para .NET 8, sem dados de depuração (`ferramentas/limpar-depuracao.py`) | `e5ea936e42e35b8bd74cdb0a3a7c138f37232e37c1374bf3781a7173a108baa1` |

## Créditos e licenças

- Operator Mod Tool, por Gb5: GPL-3.0-or-later. Código escrito com ajuda de IA (Claude).
- [MelonLoader](https://github.com/LavaGang/MelonLoader), de Lava Gang (Apache 2.0). [Cpp2IL](https://github.com/SamboyCoding/Cpp2IL), de Sam Byass (MIT).

Projeto não oficial, sem ligação com a VECTOR INTERACTIVE.
