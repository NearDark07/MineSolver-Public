# Avisos de terceiros / Third-party notices

*Index in Portuguese of the third-party components included in the application. The license texts in the `licencas` folder are the
original ones, unmodified.*

A licença MIT do MineSolver cobre somente o código e os recursos próprios do projeto. O aplicativo publicado inclui os componentes
abaixo, que continuam sob as licenças de seus autores. Os textos completos estão na pasta `licencas`.

## .NET (Microsoft)

| Componente | Licença | Texto |
| --- | --- | --- |
| Executável inicial do .NET 10, base de `MineSolver.exe` | MIT | `dotnet-runtime.txt` e `dotnet-runtime-THIRD-PARTY-NOTICES.txt` |

O pacote não inclui o .NET. O aplicativo usa o .NET 10 Desktop Runtime, que o usuário obtém da Microsoft e instala separadamente, sob os
termos dela. As funções do Windows são chamadas no próprio sistema; nenhum arquivo do Windows ou do SDK do Windows é distribuído.

## Visão computacional

| Componente | Licença | Texto |
| --- | --- | --- |
| OpenCvSharp 4.13 (`OpenCvSharp.dll`, `OpenCvSharpExtern.dll`) | Apache 2.0 | `OpenCvSharp.txt` |
| OpenCV 4.13 | Apache 2.0 | `OpenCV.txt`, `OpenCV-COPYRIGHT.txt` e `OpenCV-BSD.txt` |

`OpenCvSharpExtern.dll` vem do pacote oficial `OpenCvSharp4.runtime.win.slim`, sem modificação. Ela incorpora, além do OpenCV,
bibliotecas que acompanham a compilação dele:

| Componente | Licença | Texto |
| --- | --- | --- |
| libjpeg-turbo | IJG e BSD de 3 cláusulas | `libjpeg-turbo.txt` e `libjpeg-turbo-IJG.txt` |
| libpng | PNG Reference Library License 2 | `libpng.txt` |
| libtiff | libtiff | `libtiff.txt` |
| libwebp | BSD de 3 cláusulas | `libwebp.txt` e `libwebp-PATENTS.txt` |
| zlib | zlib | `zlib.txt` |
| liblzma (XZ Utils) | 0BSD | `liblzma.txt` |
| OpenJPEG | BSD de 2 cláusulas | `OpenJPEG.txt` |
| OpenEXR | BSD de 3 cláusulas | `OpenEXR.txt` |
| Protocol Buffers | BSD de 3 cláusulas | `protobuf.txt` |
| FlatBuffers | Apache 2.0 | `FlatBuffers.txt` |
| quirc | ISC | `quirc.txt` |
| Berkeley SoftFloat | BSD de 3 cláusulas | `SoftFloat.txt` |
| Tabela do detector MSER (MSCR) | BSD de 3 cláusulas | `MSCR.txt` |
| FLANN | BSD de 2 cláusulas e Boost 1.0 | `FLANN.txt` |
| Importador Torch do módulo dnn | BSD de 3 cláusulas | `Torch.txt` |
| Código de outros autores nos módulos do OpenCV | BSD, MIT, zlib e avisos próprios | `OpenCV-codigo-incorporado.txt` |
| Intel ITT API | BSD de 3 cláusulas | `Intel-ITT.txt` |
| Intel Integrated Performance Primitives | Intel Simplified Software License | `Intel-IPP.txt` |
| Cabeçalhos OpenCL (Khronos) | Khronos, no estilo MIT | `OpenCL-Headers.txt` |
| Rotinas OpenCL da AMD | BSD de 2 cláusulas | `AMD-OpenCL.txt` |

This software is based in part on the work of the Independent JPEG Group.

This product includes software developed by the University of California, Berkeley and its contributors.

## Somente para desenvolvimento

Os testes usam xunit e xunit.runner.visualstudio (Apache 2.0) e Microsoft.NET.Test.Sdk (MIT). Esses pacotes são obtidos do NuGet
durante a compilação dos testes e não acompanham o aplicativo.

## Marcas

Microsoft, Windows, Microsoft Store e Microsoft Minesweeper são marcas da Microsoft. O MineSolver é um projeto independente, sem
vínculo, patrocínio ou endosso da Microsoft, e não contém imagens, sons ou outros recursos extraídos do jogo.
