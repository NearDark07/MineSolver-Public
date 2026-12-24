# Testes

```powershell
dotnet test MineSolver.slnx -c Release
```

Os testes não interagem com a área de trabalho e não precisam do jogo instalado.

| Projeto | O que verifica |
| --- | --- |
| `MineSolver.Core.Tests` | Solver comparado com força bruta em tabuleiros sorteados, casos conhecidos, regras dos modos, Caça ao Tesouro e regiões não jogáveis |
| `MineSolver.Vision.Tests` | Leitura de telas sintéticas em várias dimensões e escalas: casas, contadores, modos, diálogo de vitória, obstruções e recusas |
| `MineSolver.Automation.Tests` | Execução em um jogo simulado: lotes, paradas, objetivos dos desafios, modo contínuo e palpites opcionais |

## Imagens sintéticas

As imagens usadas nos testes são desenhadas por código em `Screen.cs`; nenhuma é captura do jogo. Os símbolos partem das mesmas formas
de referência usadas pelo leitor. Esses testes comprovam a localização da grade, a tolerância a escalas, a combinação de cor e forma e
as recusas, mas não medem a semelhança das formas com o jogo.

## Testes que não acompanham o repositório

A leitura também é verificada em um conjunto de capturas reais, mantido em ambiente privado por conter elementos visuais do jogo e
dados de perfil. Esse conjunto não é distribuído, e seus resultados não podem ser reproduzidos somente com este repositório.

A interface gráfica e o envio de cliques não têm cobertura automatizada; são validados manualmente no jogo.

Ao alterar a leitura, confira o resultado no jogo com **Capturar e analisar (F5)**, que não envia cliques.
