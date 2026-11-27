<p align="center">
  <img src="../assets/icons/editor-256.png" width="96" alt="Sandcastle Editor">
  <img src="../assets/icons/launcher-256.png" width="96" alt="Iniciador do Sandcastle">
</p>

<h1 align="center">Sandcastle</h1>

<p align="center">
  <a href="../README.md">English</a> · <a href="README.de.md">Deutsch</a> · <a href="README.fr.md">Français</a> ·
  <a href="README.es.md">Español</a> · <b>Português</b>
</p>

O Sandcastle é uma interface simples para o **Windows Sandbox** – o Windows limpo e isolado que é executado numa
janela do seu PC e esquece tudo ao fechar. Em vez de escrever ficheiros `.wsb` à mão, cria configurações num editor
guiado em que cada definição é explicada de forma clara e inicia-as com um clique.

O Windows Sandbox não traz nada disto: de origem, abre um Windows vazio que serve para navegar um pouco, e tudo o
resto – pastas partilhadas, um comando de arranque ou ferramentas pré-instaladas – obriga a editar XML à mão. O
Sandcastle é a interface que a Microsoft deixou de fora e transforma o Windows Sandbox numa ferramenta para trabalho
a sério: testar software, abrir ficheiros pouco fiáveis ou ter uma caixa de ferramentas pronta a usar.

O Sandcastle é composto por dois programas:

| Programa | Função |
|---|---|
| **Sandcastle Editor** | Criar, editar, duplicar e eliminar configurações; importar e exportar ficheiros `.wsb`; criar cópias de segurança de todas as configurações e restaurá-las. |
| **Iniciador do Sandcastle** | Mostra as suas configurações como mosaicos e inicia-as com um clique; cria atalhos no ambiente de trabalho. |

## Funcionalidades

- **Todas as definições do Windows Sandbox** – rede, pastas partilhadas (só de leitura ou com escrita), comando de
  arranque, aceleração gráfica (vGPU), microfone, câmara Web, impressoras, área de transferência, cliente protegido
  e memória – cada uma com uma explicação do que faz e do seu impacto na segurança.
- **Instalação automática de programas** em cada arranque: 7-Zip, Notepad++, VLC, Firefox, Sysinternals e milhares
  de outros do catálogo do winget. Os instaladores são transferidos uma vez e instalados sem perguntas – mesmo que a
  sandbox não tenha Internet.
- **Modelos** para utilizações típicas: navegação segura, testar software, caixa de ferramentas, isolamento máximo.
- **Verificação em tempo real** que avisa sobre pastas inexistentes, partilhas com escrita arriscadas e outros erros.
- **Atalhos no ambiente de trabalho** que iniciam diretamente uma configuração.
- **Cópia de segurança e restauro** de todas as configurações num único ficheiro `.zip` – por exemplo, para as levar para outro PC.
- **Cinco idiomas**: English, Deutsch, Français, Español, Português – por predefinição, o idioma do Windows.
- Modo claro e escuro, tal como o Windows.

## Requisitos

- Windows 10 ou 11 **Pro, Enterprise ou Education** com a funcionalidade *Windows Sandbox* ativada
  (menu Iniciar → «Ativar ou desativar funcionalidades do Windows» → *Windows Sandbox* e reiniciar).
- [.NET 11 Desktop Runtime](https://dotnet.microsoft.com/download) – desnecessário nas compilações autónomas.
- Para a instalação automática de programas: o Gestor de Pacotes do Windows (*Instalador de Aplicações* da
  Microsoft Store).

## Primeiros passos

1. Transfira e extraia um arquivo de versão, ou compile-o (ver abaixo).
2. Inicie o **Sandcastle.Editor.exe**, clique em **Nova configuração** e escolha um modelo.
3. Ajuste as definições, **Guarde** e inicie a sandbox a partir do editor (**Testar**) ou com o
   **Sandcastle.Launcher.exe**.

Mantenha os dois programas na mesma pasta – é aí que se encontram um ao outro.

## Resolução de problemas

**«A ligação ao ambiente do Windows Sandbox foi perdida» ou a sandbox fica bloqueada ao carregar:** a causa é
frequentemente o controlador gráfico. Defina *Aceleração gráfica (vGPU)* como *Desativado* na configuração.

## Compilação

```powershell
.\build.ps1                                   # compilar (Release)
.\build.ps1 -Package zip                      # pasta pronta a usar + .zip em artifacts\release
.\build.ps1 -Bump minor -Icons -Clean -Package both -Tag   # versão completa
```

Requer o SDK do .NET 11. As opções do script, a estrutura do projeto, as traduções e os ícones estão descritos na
documentação para programadores (em inglês): **[DEVELOPMENT.md](DEVELOPMENT.md)**.

## Licença

[GPL-3.0-or-later](../LICENSE) - Copyright (c) 2026 LostPing. As versões modificadas que sejam distribuídas têm de ser publicadas sob a mesma licença, incluindo o respetivo código-fonte.
