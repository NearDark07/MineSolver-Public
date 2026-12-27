# MineSolver

[English](README.md) · **Português (Brasil)**

MineSolver é um aplicativo para Windows que lê o tabuleiro do **Microsoft Minesweeper**, da Microsoft Store, resolve a partida por
lógica exata e, quando solicitado, executa as jogadas.

Foi desenvolvido especificamente para esse jogo. Outras versões de Campo Minado não foram testadas.

Versão atual: **1.2.0** ([histórico de versões](CHANGELOG.pt-BR.md))

![Interface do MineSolver com um tabuleiro de demonstração](docs/imagens/interface.pt-BR.png)

*Tabuleiro de demonstração gerado por código; não é uma captura do jogo.*

## Recursos

- **Leitura visual do tabuleiro:** dimensões, números, bandeiras, contadores e modo da partida são obtidos da imagem da janela.
- **Resolução exata:** uma casa só é apresentada como segura ou como mina quando isso vale em todas as configurações possíveis.
- **Seis modos:** Normal e os desafios Bandeiras, Detonação, Clássico, Toques e Caça ao Tesouro, com reconhecimento automático ou
  escolha manual.
- **Execução automática ou supervisionada:** o aplicativo pode jogar a partida, executar uma única jogada ou apenas mostrar as
  conclusões, sem clicar.
- **Primeira jogada opcional:** com o tabuleiro ainda fechado, pode abrir a primeira casa.
- **Modo contínuo opcional:** depois de vencer uma partida Normal, seleciona "Novo Jogo" e prossegue.
- **Jogadas probabilísticas opcionais:** sem jogada garantida útil, pode fazer a mais favorável, pelas chances calculadas. Desligadas
  por padrão; podem causar erros e derrotas.
- **Atalhos:** F1 inicia ou continua com o jogo em primeiro plano; F2 e F8 interrompem mesmo sem foco no aplicativo. Um clique já em
  andamento pode terminar. Um clique seu na janela do jogo ou a troca de janela também interrompem a execução.
- **Temas claro e escuro.**
- **Interface em português (Brasil) e em inglês:** o idioma inicial segue o do Windows, com inglês para os demais, e pode ser trocado
  no seletor ao lado do tema. A escolha é independente do idioma do jogo.

O MineSolver funciona localmente. Não usa inteligência artificial para jogar, não depende de API externa e não acessa a internet.

## Requisitos

- Windows 10 versão 2004 ou superior, ou Windows 11, em 64 bits. A validação foi feita no Windows 11.
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) para Windows x64, da Microsoft.
- Microsoft Minesweeper instalado pela Microsoft Store.
- Jogo com o **tema clássico**, em **Português (Brasil)** ou **inglês (Estados Unidos)**. Outros idiomas e temas não foram validados.

## Instalação

1. Instale o [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), se ainda não o tiver: na seção **.NET Desktop Runtime**, escolha **x64**. Sem ele, o
   aplicativo não abre, e o Windows mostra um aviso com o endereço para baixá-lo.
2. Baixe `MineSolver-v1.2.0-win-x64.zip` na página de versões do repositório.
3. Se desejar, compare o SHA-256 do arquivo com o valor publicado em `SHA256SUMS.txt`:

   ```powershell
   Get-FileHash MineSolver-v1.2.0-win-x64.zip
   ```

4. Extraia o conteúdo para uma pasta em que seu usuário possa gravar e execute `MineSolver.exe`.

O executável não tem assinatura digital; por isso, o Windows pode exibir um aviso na primeira abertura. Para remover o aplicativo,
apague a pasta: o aplicativo não instala nada fora dela. O .NET pode ser removido nas configurações do Windows, se nenhum outro programa o
usar.

## Uso

1. Abra o Microsoft Minesweeper, escolha o modo e a dificuldade e deixe o tabuleiro visível.
2. No MineSolver, selecione **Organizar janelas** para posicionar o jogo à esquerda e o aplicativo à direita.
3. Selecione **Capturar e analisar (F5)** para ver as conclusões. Nenhum clique é feito no jogo.
4. Selecione **Iniciar automático** para executar a partida ou **Executar uma jogada** para avançar uma jogada por vez.
5. Use **Pausar**, **Continuar** e **Encerrar** para controlar a execução, ou pressione **F2** ou **F8** para interrompê-la.

### Atalhos

| Tecla | Comportamento |
| --- | --- |
| F1 | Inicia ou continua, somente com o Microsoft Minesweeper em primeiro plano. Nos outros programas, o F1 mantém sua função. |
| F2 e F8 | Interrompem a execução, com qualquer janela em foco. |
| F5 | Captura e analisa, com o MineSolver em foco. |

Os atalhos são fixos. Se o F8 não estiver disponível, a automação não é iniciada; se outro programa usar o F2, fica somente o F8.

### Opções

| Opção | Comportamento |
| --- | --- |
| Modo | Automático, por padrão, ou um modo fixo. Se o reconhecimento for inconclusivo, o aplicativo aguarda a escolha manual. |
| Fazer a primeira jogada | Abre uma casa qualquer quando o tabuleiro está inteiramente fechado. Na Caça ao Tesouro, essa casa pode custar uma vida e só é aberta com duas ou mais. |
| Modo contínuo | Inicia uma nova partida Normal depois de cada vitória. |
| Permitir jogadas probabilísticas | Sem jogada garantida útil, faz a mais favorável, uma por vez. **Pode causar erros e derrotas.** |
| Marcar minas com bandeira | Marca as minas comprovadas nos modos em que a marcação é opcional. |
| Chutar o tesouro | Caça ao Tesouro: sem jogada garantida, abre a casa que corresponde ao padrão do baú. |
| Contra o relógio | Caça ao Tesouro: faz o mesmo palpite assim que o padrão aparece. |

Todas começam desmarcadas e ficam sempre disponíveis; as que não servem ao modo atual não têm efeito. As duas opções do tesouro abrem
casas por **palpite**, podem custar uma vida e só atuam quando restam duas vidas ou mais.

### Jogadas probabilísticas

As jogadas garantidas vêm sempre primeiro. Sem elas, o aplicativo calcula a chance de mina de cada casa, faz uma única jogada, captura e
analisa de novo. Com a opção desmarcada, somente o que está comprovado é jogado.

| Modo | Jogada |
| --- | --- |
| Normal | Abre a casa com menor chance de mina. Se for mina, a partida é perdida e a execução para. |
| Clássico, Toques e Caça ao Tesouro | Abre a casa com menor chance de mina, somente com duas vidas ou mais lidas: a última nunca é arriscada. Na Caça ao Tesouro, as opções do tesouro vêm antes. |
| Bandeiras | Marca a mina mais provável, considerando certas as bandeiras já postas. O jogo só as confere na última; veja nele o resultado. |
| Detonação | Com toques de sobra, abre uma casa comprovadamente segura que possa informar algo; sem isso, detona a mina mais provável. Sem toque de sobra, só detona minas comprovadas. |

As chances vêm da contagem de todas as configurações possíveis. Quando o total de minas não é conhecido, como na Detonação, ou o
tabuleiro é complexo demais para ser contado a tempo, elas são uma estimativa. Sem estimativa, a execução para e informa o motivo.

### Comportamento durante a execução

- Antes de cada clique, o aplicativo confere a janela (identidade, posição, tamanho, foco e o que está por cima dela) e o conteúdo
  visual: a imagem precisa ser recente, e a casa precisa estar como na análise. Se a imagem não puder ser confirmada, a execução para.
- Quando um anúncio ou uma tela desconhecida é identificado, o aplicativo espera ou interrompe e informa o motivo.
- Se a entrega de um clique não puder ser confirmada, a execução para e o clique não é repetido.
- Essas conferências reduzem o risco de um clique indevido, mas não o eliminam: a leitura é visual, e o jogo pode mudar entre a
  conferência e o clique. Acompanhe a execução; **F2**, **F8**, um clique seu no jogo ou a troca de janela a interrompem.
- O aplicativo não navega pelos menus nem escolhe modo, dificuldade ou data.

### Dados locais

Durante o uso normal, o MineSolver grava arquivos apenas na própria pasta:

| Item | Conteúdo |
| --- | --- |
| `registros` | Registro técnico das execuções, com os arquivos dos últimos dias de uso (cerca de sete) |
| `capturas` | Capturas da janela do jogo, ou imagens que você abrir e salvar, cada uma com um arquivo de texto, salvas manualmente, ao confirmar números ou em algumas paradas; limitadas às 30 mais recentes |
| `tema.txt` | Preferência de tema |
| `idioma.txt` | Idioma escolhido no seletor |
| `numeros-confirmados.txt` | Números confirmados manualmente na leitura |

O limite de quantidade só apaga arquivos reconhecidos como do aplicativo, pelo nome e pelo conteúdo. Ainda assim, evite guardar
arquivos seus nessas pastas. Os comandos de diagnóstico abaixo gravam nos arquivos indicados por quem os executa.

O aplicativo não envia nada pela rede. As capturas podem mostrar seu nome de jogador e sua imagem de perfil, e os registros podem conter o caminho
da pasta em que o aplicativo está. O resultado de `--verificar` contém o tamanho das janelas na sua tela. Verifique esses arquivos antes de compartilhá-los, por exemplo ao relatar um problema.

### Diagnóstico

Dois comandos opcionais funcionam sem abrir a janela do aplicativo, mover o mouse ou clicar:

| Comando | O que faz |
| --- | --- |
| `MineSolver.exe --verificar resultado.txt` | Testa as teclas F8, F2 e F1, a observação do mouse, a execução única e a detecção do jogo, e grava o resultado no arquivo indicado |
| `MineSolver.exe --render imagem.png saida.png` | Analisa uma imagem e grava a interface em `saida.png` e um resumo em `saida.txt`. Com `jogo` no lugar da imagem, captura a janela do jogo |

Arquivos existentes com os nomes indicados são substituídos. Detalhes em [arquitetura](docs/arquitetura.md#diagnóstico). Os registros da pasta `registros` são escritos em português,
independentemente do idioma da interface.

## Compilação

É necessário o [SDK do .NET 10](https://dotnet.microsoft.com/download). A primeira compilação obtém os pacotes no NuGet.

```powershell
dotnet publish src/MineSolver.App -c Release -o app
```

```powershell
dotnet test MineSolver.slnx -c Release
```

O primeiro comando gera o aplicativo na pasta `app`; o segundo executa os testes automatizados, que não movem o mouse nem capturam a
tela.

## Estrutura

| Pasta | Conteúdo |
| --- | --- |
| `src/MineSolver.Core` | Motor matemático e regras de cada modo |
| `src/MineSolver.Vision` | Leitura do tabuleiro, dos contadores, do modo e do diálogo de vitória |
| `src/MineSolver.Automation` | Planejamento e conferência das jogadas, modo contínuo e paradas |
| `src/MineSolver.App` | Interface (WPF), captura da janela e envio dos cliques |
| `tests` | Testes automatizados |
| `docs` | [Arquitetura](docs/arquitetura.md) e [testes](docs/testes.md) |

## Limitações conhecidas

- Sem jogada garantida, o aplicativo para e aguarda uma jogada manual, exceto quando as jogadas probabilísticas ou as opções de
  palpite da Caça ao Tesouro estão marcadas. Essas jogadas podem errar e perder a partida.
- O reinício automático funciona somente depois de vitórias em partidas Normais. Desafios e derrotas não são reiniciados, e um
  anúncio que precise ser fechado depende de ação manual.
- Depois de uma pausa com bandeiras ou minas detonadas no tabuleiro, o total de minas só é usado se a tela o confirmar. Sem ele,
  pode haver menos jogadas garantidas.
- Animações do jogo podem impedir a leitura por alguns instantes ou causar a leitura incorreta de um número. Uma nova análise
  costuma resolver.
- O número 8 é reconhecido por um modelo que ainda não foi confirmado em partida; quando aparece, a execução pausa para conferência.
- Uma atualização visual do jogo pode exigir ajustes na leitura.
- Configurações com vários monitores ou escalas diferentes tiveram validação limitada.

## Uso de inteligência artificial no desenvolvimento

MineSolver é um projeto independente idealizado e conduzido por NearDark07, desenvolvido com assistência de ferramentas de
inteligência artificial, incluindo Claude e ChatGPT, e validado por testes automatizados e partidas reais.

## Licença

O código do MineSolver é distribuído sob a [licença MIT](LICENSE). Os componentes de terceiros mantêm suas próprias licenças, listadas
em [AVISOS-DE-TERCEIROS.md](AVISOS-DE-TERCEIROS.md).

MineSolver é um projeto independente, sem vínculo, patrocínio ou endosso da Microsoft. Microsoft Minesweeper é marca da Microsoft.
