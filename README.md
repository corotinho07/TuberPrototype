# TuberPrototype (Unity / C#)

![Unity](https://img.shields.io/badge/Unity-2021.3%2B%20%7C%202022.3%2B%20%7C%20Unity%206-black?logo=unity)
![C#](https://img.shields.io/badge/Language-C%23-239120?logo=csharp)
![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)

Protótipo original em **Unity (C#)** de um jogo de simulação de criador de conteúdo (*tycoon/idle*), combinando customização isométrica de estúdio, economia com proteção anti-cheat, incubação com timer offline, minigame de garra (**Craniac**) e **4 mecânicas estratégicas de cálculo mental** (porcentagem, razão e proporção).

## Principais Funcionalidades

### Sistemas Core e Minigames

* **Loop de Conteúdo e Economia:** gestão de *Views*, *Inscritos*, *BUX*, *Brains*, progressão exponencial de XP/Níveis, multiplicadores temporários (*boosts*) e emissão de bolhas interativas.
* **Integridade e Persistência:** validação básica contra adulteração de relógio do dispositivo e checksum determinístico (FNV-1a) sobre saldos críticos, com exportação/importação de save em JSON.
* **Grade Isométrica do Quarto:** projeção isométrica configurável (`GridToWorld` / `WorldToGrid`), validação de limites (`Boundary`), rotação de móveis, controle de ocupação e cálculo de sinergia por categoria.
* **Incubação de Ovos e Entregas Offline:** cálculo de progresso baseado em timestamp UTC real mesmo com o jogo fechado, aceleração ao publicar vídeos do tema favorito do ovo e opção de *skip* com BUX.
* **Minigame Craniac:** máquina de estados completa (`Idle`, `Aiming`, `Dropping`, `Grabbing`, `Retracting`, `ResolvingReward`) com física 2D, spawner de esferas por raridade e chance controlada de escape durante a subida.

## Mecânicas Estratégicas de Cálculo Mental

O jogo transforma decisões econômicas e de gerenciamento em desafios rápidos de raciocínio matemático:

| # | Mecânica | Conceito Matemático | Como Funciona | Escolha Ótima | Escolha Subótima (`-15%`) |
| :---: | :--- | :--- | :--- | :--- | :--- |
| **1** | **Criação de Vídeos e Algoritmo** | Porcentagem | O jogador compara duas propostas antes de gravar (ex.: base `1.000` + `20%` vs. base `600` + `80%`). | Conquista o selo **Vídeo Viral** (`2x` views finais). | Vídeo é publicado normalmente com redução de `15%` na recompensa. |
| **2** | **Vibe do Estúdio** | Razão e Proporção | O público exige uma razão exata entre tags de itens no quarto (ex.: `3:2` entre *Tecnologia* e *Decoração*). | Ativa multiplicador de audiência (`1.4x` a `2.0x`). | Mantém `1.0x` até que a proporção do cenário seja ajustada. |
| **3** | **Patrocínio ("Sponsor Eagle") e Loja** | Porcentagem e Custo Unitário | Pop-up com duas ofertas concorrentes (`%` dos inscritos atuais vs. `%` do lucro do último vídeo) e promoções de pacotes na loja. | Recebe 100% da oferta + bônus (`+2 BUX` no patrocínio ou `+1 Brain` na loja). | Recebe a oferta/compra normalmente com penalidade de `15%` no ganho/desconto. |
| **4** | **Otimização de Renderização** | Razão e Porcentagem Sucessiva | Em entregas cronometradas, o jogador recebe 3 cartas (`%`, fração e minutos fixos) e decide qual corta mais tempo naquele instante. | Redução total + `10%` de bônus de eficiência. | Redução aplicada com `15%` menos eficiência. |

### As 3 Regras de Ouro de Design

1. **Sem Game Over, com Incentivo Real (`-15%`):** nenhum erro de cálculo cancela a recompensa nem trava o progresso, mas escolhas matematicamente inferiores sofrem penalidade configurável de `15%` (`suboptimalRewardPenalty = 0.15f`) para estimular a análise antes da decisão.
2. **Números Amigáveis:** todas as propostas utilizam múltiplos limpos (`100`, `200`, `400`, `600`, `1000`...) e porcentagens redondas (`10%`, `20%`, `25%`, `50%`, `75%`, `80%`), permitindo cálculo mental fluido.
3. **Escalonamento Progressivo por Nível:**
   * **Níveis 1–2 (`Tier1_Basico`):** porcentagens simples (`10%`, `20%`, `50%`) e razão `1:2`.
   * **Níveis 3–4 (`Tier2_Intermediario`):** porcentagens intermediárias (`25%`, `30%`, `40%`, `75%`, `80%`), razões `2:3` / `3:2` e frações `1/3` / `1/4`.
   * **Nível 5+ (`Tier3_Avancado`):** pool completo de porcentagens, razão `3:4` e pacotes promocionais avançados.

## Arquitetura e Estrutura de Pastas

A comunicação entre lógica de domínio, grade espacial e interface é desacoplada por eventos C# (`event Action`), evitando dependências circulares:

```text
TuberPrototype/
├── .gitignore
├── LICENSE
├── README.md
├── TuberPrototype.code-workspace
└── Assets/
    └── Scripts/
        └── TuberPrototype/
            ├── TuberGameData.cs               # Estado central (BaseGameState), moedas e itens do quarto
            ├── TuberModule4Data.cs            # Estruturas de ovos, mascotes, entregas e estados do Craniac
            ├── MathChallengesData.cs          # DTOs das 4 mecânicas matemáticas e tiers de dificuldade
            ├── FriendlyMathGenerator.cs       # Gerador de números amigáveis e escalonamento por nível
            ├── IsometricRoomGrid.cs           # Grade isométrica, limites, rotação, catálogo e sinergia
            ├── TuberProgressionSystem.cs      # Economia, produção de vídeo, XP, boosts, bolhas e AntiCheat
            ├── StudioVibeSystem.cs            # Verificação de razão e proporção do estúdio
            ├── TuberIncubationManager.cs      # Incubação de ovos, fila de entregas e sync offline UTC
            ├── CraniacPrizeBall.cs            # Física 2D das esferas de prêmio do Craniac
            ├── CraniacMinigameController.cs   # Máquina de estados e spawner da garra física
            ├── TuberMathGameplayController.cs # Orquestração das mecânicas matemáticas e penalidade de 15%
            └── TuberUIManager.cs              # Camada de HUD e painéis desacoplada por eventos
```

## Como Rodar no Unity

### Pré-requisitos

* **Unity 2021.3 LTS**, **2022.3 LTS** ou **Unity 6**
* Pacote **TextMeshPro (`TMPro`)** instalado no projeto

### Passo a Passo de Montagem da Cena

1. Clone este repositório e abra a pasta `TuberPrototype` pelo **Unity Hub** (ou copie `Assets/Scripts/TuberPrototype/` para um projeto Unity existente).
2. **Crie um `GameObject` vazio chamado `GameSystems`** e adicione os componentes:
   * `IsometricRoomGrid`
   * `TuberProgressionSystem`
   * `StudioVibeSystem`
   * `TuberIncubationManager`
   * `TuberMathGameplayController`
3. **Configure a Câmera Principal:** altere a projeção para **Orthographic** na posição `(0, 2, -10)` para visualizar a malha isométrica desenhada pelos *Gizmos* na aba *Scene*.
4. **Configure o Minigame Craniac:**
   * Crie um `GameObject` chamado `CraniacMachine` e anexe `CraniacMinigameController`.
   * Crie os objetos filhos `Claw` e `ClawTip` e vincule-os no Inspector.
   * Adicione três paredes com `BoxCollider2D` (esquerda, direita e fundo) cercando a área amarela do *Gizmo* de spawn.
5. **Configure a Interface (`Canvas`):**
   * Anexe `TuberUIManager` ao seu `Canvas`.
   * Vincule os campos de `TMP_Text`, o `Slider` de progresso de vídeo e os painéis de desafio (`videoChallengePanel`, `sponsorPopupPanel`, `shopPromotionPanel` e `renderOptimizationPanel`).
   * Conecte os eventos `OnClick()` dos botões aos métodos públicos `OnClick...` expostos no `TuberUIManager`.

## Próximos Passos (Roadmap Sugerido)

- [ ] Adicionar sprites isométricos e prefabs artísticos para os itens do catálogo.
- [ ] Criar cena de exemplo pronta (`MainScene.unity`) com HUD e painéis pré-montados.
- [ ] Integrar backend em nuvem (ex.: BrainCloud / PlayFab) consumindo `ExportSaveJson()` e `ExportModule4Json()`.
- [ ] Adicionar efeitos sonoros e feedback visual (partículas) para o selo **Vídeo Viral** e captura no **Craniac**.

## Autor

Desenvolvido por **[@corotinho07](https://github.com/corotinho07)**

## Licença

Este projeto está licenciado sob a **Licença MIT** — consulte o arquivo [LICENSE](./LICENSE) para mais detalhes.#   t u b e r - p o r t o t i p o  
 #   t u b e r - p o r t o t i p o  
 #   T u b e r P r o t o t y p e  
 