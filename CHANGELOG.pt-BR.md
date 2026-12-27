# Histórico de versões

[English](CHANGELOG.md) · **Português (Brasil)**

O projeto segue o versionamento semântico (maior.menor.correção).

## 1.2.0

- Nova opção "Permitir jogadas probabilísticas", desligada por padrão. Sem jogada garantida útil, o aplicativo faz a mais favorável ao
  objetivo do modo, uma por vez, e analisa o tabuleiro de novo. Pode causar erros e derrotas. Desligada, nada muda.
- No Clássico, nos Toques e na Caça ao Tesouro, a jogada probabilística exige duas vidas ou mais; a última nunca é arriscada.
- Na Detonação, com a opção ligada, os toques que sobram abrem casas comprovadamente seguras que possam trazer informação nova.
  Sem toque excedente, só minas comprovadas são detonadas.
- Todas as opções ficam sempre disponíveis; as que não servem ao modo atual não têm efeito.
- Atalhos: F1 inicia ou continua com o jogo em primeiro plano, e F2 interrompe a execução, como o F8.
- O motor de jogadas garantidas, a leitura, a captura e as regras dos modos não mudaram.

## 1.1.0

- Interface em português (Brasil) e em inglês, com seletor ao lado do tema. O idioma inicial segue o do Windows, com inglês para os
  demais, e a escolha fica guardada no computador.
- Compatibilidade com o jogo em inglês (Estados Unidos), no tema clássico. A compatibilidade com o jogo em português foi mantida.
- Corrigido: o modo contínuo podia parar no diálogo de vitória quando o cursor ficava sobre o botão de nova partida.
- Os textos da interface passaram a ficar em um catálogo único, com os idiomas lado a lado.
- O motor matemático, a captura, a execução e as proteções não mudaram.

## 1.0.2

Primeira versão destinada à distribuição pública. As anteriores não tiveram distribuição pública.

### Recursos

- Leitura visual do tabuleiro, dos contadores e do modo da partida.
- Resolução por lógica exata, sem estimativa de probabilidade.
- Suporte ao modo Normal e aos desafios Bandeiras, Detonação, Clássico, Toques e Caça ao Tesouro.
- Execução automática em lotes, execução de uma jogada por vez e análise sem cliques.
- Primeira jogada, modo contínuo, marcação de minas e palpites da Caça ao Tesouro como opções.
- Interrupção por F8, por clique do usuário no jogo ou por troca de janela.
- Temas claro e escuro.

### Correções em relação à versão 1.0.1

- O total de minas de um desafio podia ser usado em outro, de mesmo tamanho, e levar a conclusões erradas. Agora ele só é mantido
  quando a tela comprova que é a mesma partida. O mesmo cuidado vale para a quantidade de baús e para o modo reconhecido.
- No modo Normal, o total de minas não depende mais do contador logo após marcar bandeiras, quando ele pode estar atrasado.
- A conferência antes de cada clique podia usar uma imagem atrasada da janela. Agora exige uma imagem recente, sem quadros perdidos depois
  dela; se não for possível obtê-la, a execução para.
- Um clique cuja soltura não foi confirmada não é mais tratado como entregue: a execução para e o clique não é repetido.
- A limpeza automática das pastas `capturas` e `registros` só apaga arquivos com nome e conteúdo no formato do aplicativo.
- A mensagem de captura salva só aparece depois da gravação. Uma falha é informada e não interrompe a automação.
- A análise mostrada ao fim da execução e ao trocar de modo não bloqueia mais a janela.
- Executar uma jogada durante uma pausa não impede mais de usar **Continuar**.
- O pacote não inclui mais o .NET: é preciso ter o .NET 10 Desktop Runtime da Microsoft instalado. A captura chama o Windows diretamente,
  e nenhum arquivo do SDK do Windows acompanha o aplicativo.
- Removido código que consultava títulos de janelas.

### Alterações da versão 1.0.1 em relação à 1.0.0

- As regiões não jogáveis do tabuleiro interpretado exibem o símbolo do desafio, no formato e no tamanho reais da região.
- Os tabuleiros real e interpretado ficam alinhados na vertical.
- As formas de referência da leitura passaram a ser desenhos próprios, gerados por código.
- Uma falha ao gravar o registro não impede mais a automação.
- O componente de visão computacional usa o pacote reduzido do OpenCvSharp, o que diminui o tamanho do aplicativo.
