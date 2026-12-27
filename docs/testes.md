# Testes

[English](testing.md) · **Português (Brasil)**

```powershell
dotnet test MineSolver.slnx -c Release
```

Os testes não interagem com a área de trabalho e não precisam do jogo instalado.

| Projeto | O que verifica |
| --- | --- |
| `MineSolver.Core.Tests` | Textos nos dois idiomas; solver comparado com força bruta em tabuleiros sorteados, casos conhecidos, probabilidades comparadas com a contagem exaustiva, regras dos modos, Caça ao Tesouro, regiões não jogáveis e continuidade do total de minas entre leituras |
| `MineSolver.Vision.Tests` | Leitura de telas sintéticas em várias dimensões e escalas: casas, contadores, modos, diálogo de vitória, obstruções e recusas |
| `MineSolver.Automation.Tests` | Execução em um jogo simulado: lotes, paradas, troca de partida, objetivos dos desafios, modo contínuo, palpites opcionais, jogadas probabilísticas com limites de vidas e toques e a decisão da tecla de início. Também a atualidade da captura, com quadros simulados, as regras de entrega dos cliques e a gravação e retenção de arquivos |

## Imagens sintéticas

As imagens usadas nos testes são desenhadas por código em `Screen.cs`; nenhuma é captura do jogo. Os símbolos partem das mesmas formas
de referência usadas pelo leitor. Esses testes comprovam a localização da grade, a tolerância a escalas, a combinação de cor e forma e
as recusas, mas não medem a semelhança das formas com o jogo.

## Testes que não acompanham o repositório

A leitura também é verificada em um conjunto de capturas reais, que não é distribuído por conter elementos visuais do
jogo. Os resultados não podem ser reproduzidos somente com este repositório.

A interface gráfica, a captura do Windows e o envio de cliques não têm cobertura automatizada; são validados manualmente no jogo. As
decisões tomadas a partir deles são testadas com dados simulados.

Ao alterar a leitura, confira o resultado no jogo com **Capturar e analisar (F5)**, que não envia cliques.
