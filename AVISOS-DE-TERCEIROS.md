# Avisos de terceiros

A licença MIT do MineSolver cobre somente o código e os recursos próprios do projeto. O aplicativo publicado inclui os componentes
abaixo, que continuam sob as licenças de seus autores. Os textos completos estão na pasta `licencas`, exceto os dois termos da
Microsoft indicados por endereço.

## .NET e Windows (Microsoft)

| Componente | Licença | Texto |
| --- | --- | --- |
| .NET Runtime 10 | MIT | `dotnet-runtime.txt` e `dotnet-runtime-THIRD-PARTY-NOTICES.txt` |
| Windows Desktop Runtime 10 (WPF) | MIT | `dotnet-windowsdesktop.txt` e `dotnet-windowsdesktop-THIRD-PARTY-NOTICES.txt` |
| C#/WinRT (`WinRT.Runtime.dll`) | MIT | `CsWinRT.txt` |
| `coreclr.dll`, `Microsoft.DiaSymReader.Native.amd64.dll`, `PresentationNative_cor3.dll`, `vcruntime140_cor3.dll`, `wpfgfx_cor3.dll` | [.NET Library License](https://dotnet.microsoft.com/dotnet_library_license.htm) | endereço ao lado |
| `D3DCompiler_47_cor3.dll`, `Microsoft.Windows.SDK.NET.dll` | [Windows SDK License](https://learn.microsoft.com/legal/windows-sdk/license) | endereço ao lado |

Os arquivos das duas últimas linhas são código distribuível da Microsoft: acompanham o aplicativo sem modificação, para que ele
funcione, e não são relicenciados. A licença MIT do MineSolver não se aplica a eles. Os termos da Microsoft impõem condições a quem os
distribui, entre elas:

- distribuí-los somente como parte de um aplicativo, nunca isoladamente;
- exigir que distribuidores e usuários finais concordem com termos que os protejam ao menos tanto quanto os da Microsoft;
- responder perante a Microsoft por reclamações relacionadas à distribuição ou ao uso do aplicativo, nos limites de cada termo.

Este resumo não substitui os termos. Quem redistribuir o pacote do MineSolver deve lê-los e cumpri-los.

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
