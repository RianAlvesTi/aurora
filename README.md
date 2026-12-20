<p align="center">
  <img src="docs/icone.png" width="96" alt="Ícone do Aurora">
</p>

<h1 align="center">Aurora</h1>

<p align="center">
  Deixe o Windows 11 bonito e leve, sempre com volta garantida.
</p>

<p align="center">
  <a href="https://github.com/RianAlvesTi/aurora/releases/latest/download/Aurora.zip"><b>⬇️ Baixar o Aurora (Windows 11, 64 bits)</b></a>
</p>

![O painel do Aurora](docs/painel-alttab.png)

## Como instalar (2 minutos)

1. **Baixe** o arquivo [Aurora.zip](https://github.com/RianAlvesTi/aurora/releases/latest/download/Aurora.zip).
2. **Extraia** o arquivo: clique com o botão direito no `Aurora.zip` → **Extrair tudo...**.
   Escolha uma pasta fixa, por exemplo `Documentos\Aurora`.
   Não abra o Aurora de dentro do .zip e não mude a pasta de lugar depois de usar:
   o cursor e o Alt+Tab ficam ligados a essa pasta.
3. **Abra** o `Aurora.exe` que está dentro da pasta.

> **Apareceu "O Windows protegeu o computador"?**
> Isso acontece com programas novos que ainda não têm uma assinatura paga. Clique em **Mais informações** e
> depois em **Executar assim mesmo**. O código do Aurora está todo aqui nesta página, aberto para quem quiser ver.

Não precisa instalar mais nada: tudo o que o Aurora precisa já vem dentro da pasta.

## O que dá para mudar

| Parte | O que faz |
|---|---|
| **Início** | Visuais prontos de 1 clique (Aurora Noite, Grafite, Névoa, Areia) com prévia antes de aplicar. Dá para salvar o seu visual num arquivo `.aurora` e mandar para um amigo. |
| **Cores** | Tema claro ou escuro, cor de destaque, transparência e sombras. Pode trocar sozinho: claro de dia, escuro de noite. |
| **Papel de parede** | Sua imagem, um degradê do visual pronto ou uma aurora animada atrás dos ícones (pausa sozinha em jogos e tela cheia). |
| **Área de Trabalho** | Tirar a setinha dos atalhos, menu completo no botão direito e esconder os ícones. |
| **Barra de tarefas e Menu Iniciar** | Ícones no centro ou à esquerda e mais de 15 visuais: vidro, aurora, só a busca, lançador grande no meio da tela... Com o botão **Testar ao vivo** você vê antes de escolher. |
| **Alt+Tab** | 10 estilos (fileira, carrossel, círculo, grade...) com as janelas ao vivo e 5 tipos de fundo. |
| **Busca rápida** | Aperte **Alt+Espaço** e digite: abre programas, configurações e pastas, e faz contas. |
| **Cursor** | Cursores que vêm com o Aurora, em 6 cores, no tamanho que você quiser. |
| **Ícones de pastas** | Pastas coloridas com símbolos, no estilo do Windows 11. |

Dica: no painel, aperte **Ctrl+F** para procurar qualquer opção pelo nome.

## Seguro e sempre com volta

- Na primeira vez que abre, o Aurora **guarda como o seu Windows estava**. O botão **Desfazer tudo** volta exatamente a isso.
- **Nunca** mexe no Windows Defender, no Windows Update nem na segurança do PC.
- Sempre que dá, usa as opções oficiais do próprio Windows.
- Quer ainda mais segurança? Antes de começar, crie um ponto de restauração do Windows:
  procure **"Criar um ponto de restauração"** no Iniciar → botão **Criar...**.

### Sobre a barra e o Menu Iniciar

Para redesenhar a barra e o Iniciar, o Aurora usa o [Windhawk](https://windhawk.net), um programa gratuito e de
código aberto usado por milhões de pessoas. Na primeira vez, o painel mostra o botão **Instalar com 1 clique**,
que baixa o Windhawk e as extensões das fontes oficiais. O Windows pede permissão uma vez.
Alguns antivírus estranham programas como o Windhawk, porque eles entram no Explorador do Windows para mudar o desenho.
Se um dia a barra travar, reinicie o PC ou use **Desfazer tudo**.

### Leve de verdade

- O painel só fica aberto enquanto você escolhe o visual. Fechado, não gasta nada.
- O ajudante do Alt+Tab, da busca e do papel animado só liga se você ligar uma dessas opções.
  Ele fica em segundo plano usando poucos MB de memória e nada de processador enquanto está parado.

## Como tirar o Aurora do PC

1. Abra o Aurora e clique em **Desfazer tudo**. Isso volta cores, barra, Iniciar, cursor, papel de parede, ícones, Alt+Tab e o resto.
2. Feche o painel e apague a pasta do Aurora.
3. Se o Windhawk foi instalado pelo Aurora e você não quer mais, desinstale em *Configurações → Aplicativos*.

## Problemas comuns

- **Alt+Espaço não abre a busca:** outro programa já usa esse atalho. A parte *Busca rápida* do painel avisa quando isso acontece.
- **A barra ou o Iniciar não mudaram:** use a versão 0.5.1 ou mais nova, abra a parte *Barra de tarefas* e, se aparecer o botão **Instalar com 1 clique**, clique nele de novo: ele completa o que faltava. Depois de aplicar, espere uns segundos.
- **A setinha dos atalhos não sumiu:** o Aurora pergunta se pode reiniciar o Explorador. Sem isso, a mudança só aparece depois de reiniciar o PC.

## Para quem programa

Feito em C# com .NET 10. O painel usa WPF; o ajudante usa só janelas do próprio Windows, sem WPF, para gastar pouca memória.

```powershell
dotnet build src\Aurora -c Release
```

Para gerar o pacote completo, o mesmo do download (cria `publish\Aurora.zip`):

```powershell
.\scripts\empacotar.ps1
```

Plano e histórico: [docs/PLANO.md](docs/PLANO.md).

## Créditos

- Barra e Menu Iniciar: extensões *Windows 11 Taskbar Styler* e *Windows 11 Start Menu Styler* do [Windhawk](https://windhawk.net), de m417z e colaboradores, com os visuais criados pela comunidade.
- Cursores: cópias recoloridas do conjunto *Purple Glowing*, de Diamond ([rw-designer.com](http://www.rw-designer.com/cursor-set/purple-glowing)), liberado em domínio público.
- Ícone, temas do Aurora, Alt+Tab, busca e papel animado: feitos para o Aurora.
