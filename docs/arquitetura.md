# Arquitetura

[English](architecture.md) · **Português (Brasil)**

O MineSolver é escrito em C# para .NET 10 e dividido em quatro projetos. As dependências seguem uma única direção: a interface conhece
a automação, que conhece a leitura e o motor matemático; o motor não conhece nenhum dos outros.

| Projeto | Responsabilidade | Dependências externas |
| --- | --- | --- |
| `MineSolver.Core` | Regras do tabuleiro, solver e regras de cada modo | nenhuma |
| `MineSolver.Vision` | Da imagem ao tabuleiro visual | OpenCvSharp |
| `MineSolver.Automation` | Planejamento, execução e conferência das jogadas | nenhuma |
| `MineSolver.App` | Interface WPF, captura da janela e envio de cliques | APIs do Windows |

## Ciclo de execução

1. **Capturar** a janela do jogo.
2. **Reconhecer** o tabuleiro, os contadores e o modo.
3. **Resolver** e reunir todas as jogadas garantidas em um lote.
4. **Executar** o lote, um clique por vez. O clique seguinte só é enviado depois que a casa anterior reage na tela.
5. **Conferir** o resultado com uma leitura completa, que serve de base para a análise seguinte.

As conclusões de uma análise permanecem válidas enquanto somente as próprias jogadas alteram o tabuleiro. Qualquer mudança inesperada
descarta o restante do lote.

Com as jogadas probabilísticas permitidas e sem jogada garantida útil, o lote dá lugar a uma única jogada, e o ciclo recomeça.

## Captura

A janela é localizada pela identidade do pacote do jogo na Microsoft Store; títulos de janelas não são consultados. A imagem é obtida por
`Windows.Graphics.Capture`, restrita a essa janela; não há código para captura de monitor. As
interfaces do Windows são chamadas diretamente (`ComRef`, `GraphicsDevice`), sem componentes do SDK do Windows.

O Windows só envia quadros quando a janela muda, e descarta quadros enquanto ninguém os lê. Por isso, a falta de um quadro novo não
prova que a tela está igual. `LiveView` aceita uma imagem como atual somente se ela foi composta há no máximo 100 ms e a fila não encheu, se chegou depois
de a fila estar vazia ou se é a primeira de uma sessão de captura recém-aberta. Uma janela parada é confirmada por essa sessão nova;
uma captura interrompida não a confirma, e a execução para depois de uma espera limitada.

## Leitura

- **Grade.** `GridLocator` encontra as faces das casas pela cor e ajusta a malha por mínimos quadrados, sem conhecer de antemão a
  quantidade de linhas e colunas. Tabuleiros possivelmente cortados são recusados.
- **Casas.** `CellClassifier` combina fundo, cor e forma. Se as evidências discordarem, a casa fica como não reconhecida e nunca
  recebe uma jogada.
- **Contadores.** `CounterReader` lê o contador de minas e, nos desafios, o quadro colorido do objetivo.
- **Modo.** `ModeReader` exige que o desenho no meio do tabuleiro e a cor do quadro lateral concordem. A partida Normal é a que não
  tem nenhum dos dois e cujo contador foi lido.
- **Diálogo de vitória.** `DialogReader` exige o painel, o título e o botão de nova partida ("Novo Jogo" ou "New Game", no mesmo idioma do título) nas posições esperadas.

As formas de referência são desenhos próprios, descritos em código por linhas, arcos e polígonos (`Templates` e `Sketch`), com
parâmetros ajustados para corresponder à aparência do jogo. O projeto não inclui imagens do jogo.

## Motor matemático

O solver trata cada número como uma restrição sobre as casas vizinhas e aplica, nesta ordem:

1. regras diretas sobre cada número;
2. comparação entre conjuntos de casas;
3. contagem de todas as configurações compatíveis em cada região independente;
4. total de minas da partida, quando é confiável.

O contador do jogo desconta as bandeiras e as minas detonadas e pode atrasar. Com marcas no tabuleiro, o total visto antes delas
(`StartingCount`) só vale em dois casos: a leitura é a conferência das próprias jogadas, ou a soma mostrada na tela dá o mesmo total e
números já revelados se repetem. Ter as mesmas dimensões, ou não haver contradição, não basta. A mesma regra vale para a quantidade de
baús, e o modo é reconhecido novamente a cada comando.

No modo Normal e em Bandeiras, a partida pode ser lida pela primeira vez já com bandeiras. Nesse caso, vale a soma que a tela mostra, depois
de duas leituras iguais. Um contador que atrasasse mais do que esse intervalo ainda daria um total errado.

Uma casa só é classificada como segura ou mina se a conclusão valer em todas as configurações. Se os números forem incompatíveis entre
si, nenhuma conclusão é apresentada. Regiões que excedem o limite de cálculo são informadas como incompletas.

### Probabilidades

`Solver.Estimate` (`Probability.cs`) é separado do motor de garantias e nunca muda as conclusões dele. Só é usado quando as jogadas
probabilísticas estão permitidas e nenhuma jogada garantida é útil. Com as mesmas regiões independentes, conta em quantas configurações
cada casa tem mina e combina as regiões com o total de minas e com as casas que não tocam nenhum número.

Sem um total confiável, a densidade de minas é deduzida dos números à vista, e o resultado é uma estimativa. A contagem é limitada a um
segundo; uma região que passe do limite não recebe jogada, e as demais são estimadas do mesmo modo. Entre chances iguais, tem preferência
a casa que mais tende a abrir o tabuleiro ou a informar sobre as vizinhas.

## Modos

O motor é o mesmo em todos os modos; mudam as ações permitidas, definidas em `ModeRules`.

| Modo | Ações |
| --- | --- |
| Normal e Clássico | Abre casas seguras; marcar minas é opcional |
| Bandeiras | Marca minas comprovadas; não abre casas |
| Detonação | Clica somente em minas comprovadas |
| Toques | Abre casas seguras; não marca minas |
| Caça ao Tesouro | Abre casas seguras e o baú comprovado; não marca minas |

As regiões sem casas jogáveis, presentes nos desafios, não contêm minas e nunca são clicadas. Na Caça ao Tesouro, `TreasureFinder` usa
a regra de que o baú fica fora da borda e tem todas as vizinhas minadas. Os palpites opcionais desse modo são jogadas separadas e nunca
fazem parte de um lote.

As jogadas probabilísticas também são separadas e seguem o objetivo de cada modo:

| Modo | Jogada probabilística |
| --- | --- |
| Normal | Abre a casa com menor chance de mina |
| Clássico, Toques e Caça ao Tesouro | O mesmo, somente com duas vidas ou mais lidas |
| Bandeiras | Marca a mina mais provável, considerando certas as bandeiras já postas |
| Detonação | Enquanto os toques superam as minas a detonar, abre uma casa comprovadamente segura que informe sobre vizinhas indefinidas; sem isso, detona a mina mais provável. Sem toque excedente, só as comprovadas |

As opções do aplicativo são independentes do modo reconhecido, que continua determinando quais ações são válidas.

## Proteções da execução

- `Clicker` é o único componente que envia cliques. Antes de cada um, confere a identidade, a posição, o tamanho, a escala e o foco da
  janela do jogo, a ausência de outra janela sobre a casa e, em uma imagem comprovadamente atual, se a casa continua igual e o
  tabuleiro não foi encoberto.
- `MouseGuard` observa o mouse durante a execução. Os eventos do usuário não são bloqueados; somente um clique do próprio aplicativo
  pode ser descartado, se as condições mudarem no instante do envio. Um clique só é considerado entregue quando o botão foi
  pressionado no ponto e solto. Sem essa confirmação, a execução para, e o botão é liberado se ainda constar
  como pressionado e o usuário não tiver pressionado nenhum botão nesse meio-tempo.
- F8 e F2 são registradas globalmente durante a execução (`HotKeys`), em linha de execução própria. Se a F8 não puder ser registrada, a
  automação não é iniciada; a F2 é uma tecla adicional.
- F1 só fica registrada enquanto a janela do jogo está em primeiro plano. `StartKey` decide se ela inicia, continua ou não faz nada; manter
  a tecla pressionada não a repete, e uma execução em andamento não é duplicada.
- Um clique sem efeito em uma casa não é repetido, e apenas uma automação pode estar ativa por vez. "Novo Jogo" pode receber
  outro clique se uma tela cobrir o diálogo e ele reaparecer, com no máximo três cliques no total.

O comando `MineSolver.exe --verificar resultado.txt` testa as teclas F8, F2 e F1, a observação do mouse, a execução única e a detecção do jogo,
sem abrir janela, mover o mouse ou clicar. As conferências feitas a cada clique não fazem parte desse teste.

## Arquivos

`ManagedFiles` grava as capturas e os registros. O resultado só indica sucesso depois de os arquivos estarem completos. A retenção apaga
apenas arquivos com nome e conteúdo do aplicativo (nas capturas, o texto guarda o resumo SHA-256 da imagem), nunca em subpastas, e não atua em pastas ou arquivos que sejam
redirecionamentos.

## Idiomas

Os textos mostrados ao usuário ficam em `MineSolver.Core/Localization`, com cada idioma lado a lado; um idioma novo é mais um parâmetro
do mesmo método, e o compilador aponta o que faltar. A leitura do tabuleiro, dos contadores e do modo usa somente cor, forma e posição,
por isso não depende do idioma do jogo. A exceção é o diálogo de vitória, que também confere o título e o botão.

## Diagnóstico

`MineSolver.exe --render imagem.png saida.png` gera a imagem da interface para um arquivo, sem abrir janela, e grava
um resumo da análise em `saida.txt`. Se o primeiro argumento for `jogo`, a imagem é uma captura da janela do jogo, sem cliques. Em caso de falha, o motivo fica em `saida.erro.txt`. Arquivos existentes com esses nomes são
substituídos.

| Variável de ambiente opcional | Valores |
| --- | --- |
| `MINESOLVER_TEMA` | `escuro` |
| `MINESOLVER_IDIOMA` | `pt-BR` ou `en-US`; vale só para a imagem gerada |
| `MINESOLVER_LAYOUT` | `painel` (janela estreita) ou `real` (somente o tabuleiro real) |
| `MINESOLVER_ALTURA` | Altura em pixels, usada com o layout `painel` |
| `MINESOLVER_MODO` | `Normal`, `Classic`, `Flags`, `Detonation`, `Taps` ou `Treasure` |
