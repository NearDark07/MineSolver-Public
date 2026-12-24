# Histórico de versões

O projeto segue o versionamento semântico (maior.menor.correção).

## 1.0.1

Primeira versão destinada à distribuição pública.

### Recursos

- Leitura visual do tabuleiro, dos contadores e do modo da partida.
- Resolução por lógica exata, sem estimativa de probabilidade.
- Suporte ao modo Normal e aos desafios Bandeiras, Detonação, Clássico, Toques e Caça ao Tesouro.
- Execução automática em lotes, execução de uma jogada por vez e análise sem cliques.
- Primeira jogada, modo contínuo, marcação de minas e palpites da Caça ao Tesouro como opções.
- Interrupção por F8, por clique do usuário no jogo ou por troca de janela.
- Temas claro e escuro.

### Alterações em relação à versão 1.0.0, não publicada

- As regiões não jogáveis do tabuleiro interpretado exibem o símbolo do desafio, no formato e no tamanho reais da região.
- Os tabuleiros real e interpretado ficam alinhados na vertical.
- As formas de referência da leitura passaram a ser desenhos próprios, gerados por código.
- Uma falha ao gravar o registro não impede mais a automação.
- O componente de visão computacional usa o pacote reduzido do OpenCvSharp, o que diminui o tamanho do aplicativo.
