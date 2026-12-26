// Os nomes de tudo que da para ver e editar: no mapa, no jogo e na tela. O mod e o app usam as mesmas tabelas.
namespace EditorInGame
{
    internal static class Rotulos
    {
        public static readonly string[,] Campos =
        {
            { "Corners", "Escanteios" }, { "Crossing", "Cruzamento" }, { "Dribbling", "Drible" },
            { "Finishing", "Finalização" }, { "FirstTouch", "Primeiro toque" }, { "FreeKicks", "Faltas" },
            { "Heading", "Cabeceio" }, { "LongShots", "Chutes de longe" }, { "LongThrows", "Laterais longos" },
            { "Marking", "Marcação" }, { "Passing", "Passe" }, { "PenaltyTaking", "Pênaltis" },
            { "Tackling", "Desarme" }, { "Technique", "Técnica" },
            { "Aggression", "Agressividade" }, { "Anticipation", "Antecipação" }, { "Bravery", "Bravura" },
            { "Composure", "Compostura" }, { "Concentration", "Concentração" }, { "Decisions", "Decisões" },
            { "Determination", "Determinação" }, { "Flair", "Imprevisibilidade" }, { "Leadership", "Liderança" },
            { "Movement", "Sem bola" }, { "Positioning", "Posicionamento" }, { "Teamwork", "Trabalho em equipe" },
            { "Vision", "Visão de jogo" }, { "WorkRate", "Índice de trabalho" },
            { "Acceleration", "Aceleração" }, { "Agility", "Agilidade" }, { "Balance", "Equilíbrio" },
            { "JumpingReach", "Impulsão" }, { "NaturalFitness", "Aptidão física" }, { "Pace", "Velocidade" },
            { "Stamina", "Resistência" }, { "Strength", "Força" }
        };

        public static readonly int[] Grupos = { 0, 14, 28, 36 };

        public static readonly string[] Titulos = { "TÉCNICOS", "MENTAIS", "FÍSICOS" };

        public static readonly string[] Ocupado = { "GameProcessing", "GameSaving", "IsDuringMatch", "IsViewingMatch", "IsOnlineGame" };

        public static readonly string[] Motivos = { "o jogo está processando", "o jogo está salvando", "há uma partida em andamento", "há uma partida na tela", "é um jogo online" };

        public static readonly string[,] Ocultos =
        {
            { "Consistency", "Consistência" }, { "ImportantMatches", "Jogos importantes" }, { "Versatility", "Versatilidade" },
            { "InjuryProneness", "Propensão a lesões (menor é melhor)" }, { "Dirtiness", "Jogo sujo (menor é melhor)" },
            { "Adaptability", "Adaptabilidade" }, { "Ambition", "Ambição" }, { "Loyalty", "Lealdade" },
            { "Pressure", "Lidar com pressão" }, { "Professionalism", "Profissionalismo" }, { "Sportsmanship", "Espírito esportivo" },
            { "Temperament", "Temperamento" }, { "Controversy", "Polêmica (menor é melhor)" }
        };

        public const int PrimeiroDaPersonalidade = 5;

        public static readonly object[,] Posicoes =
        {
            { "PosST", "Atacante", 14, 0, 1 },
            { "PosAML", "Ponta esquerda", 12, 1, 0 }, { "PosAMC", "Meia-atacante", 13, 1, 1 }, { "PosAMR", "Ponta direita", 11, 1, 2 },
            { "PosML", "Meia esquerda", 9, 2, 0 }, { "PosMC", "Meio-campo", 10, 2, 1 }, { "PosMR", "Meia direita", 8, 2, 2 },
            { "PosWBL", "Ala esquerdo", 6, 3, 0 }, { "PosDM", "Volante", 7, 3, 1 }, { "PosWBR", "Ala direito", 5, 3, 2 },
            { "PosDL", "Lateral esquerdo", 3, 4, 0 }, { "PosDC", "Zagueiro", 4, 4, 1 }, { "PosDR", "Lateral direito", 2, 4, 2 }
        };

        public static readonly string[,] Pes = { { "PeEsquerdo", "Pé esquerdo" }, { "PeDireito", "Pé direito" } };

        public static readonly string[] Preferido = { "Chuta só com o esquerdo", "Chuta com o esquerdo", "Chuta só com o direito", "Chuta com o direito", "Usa os dois pés" };

        public static readonly string[] NiveisPe = { "Fraco", "Mais ou menos", "Bom", "Forte" };

        public static readonly int[] ValorDoNivel = { 4, 10, 15, 20 };

        public static readonly string[,] DoGoleiro =
        {
            { "Reflexes", "Reflexos" }, { "Handling", "Jogo de mãos" }, { "OneOnOnes", "Um contra um" },
            { "AerialReach", "Alcance aéreo" }, { "CommandOfArea", "Comando de área" }, { "Communication", "Comunicação" },
            { "Kicking", "Chute de reposição" }, { "Throwing", "Lançamento com a mão" },
            { "RushingOut", "Tendência a sair do gol" }, { "TendencyToPunch", "Tendência a socar a bola" }, { "Eccentricity", "Excentricidade" }
        };

        public const int PrimeiroDoEstilo = 8;

        /// Os atributos que a busca do app sabe filtrar: os 36 de Campos e os que dizem a qualidade de um goleiro.
        public static readonly string[] Buscaveis = JuntarBuscaveis();

        private static string[] JuntarBuscaveis()
        {
            int linha = Campos.GetLength(0);
            var r = new string[linha + PrimeiroDoEstilo];
            for (int i = 0; i < r.Length; i++) r[i] = i < linha ? Campos[i, 0] : DoGoleiro[i - linha, 0];
            return r;
        }

        public static readonly string[,] Fisico =
        {
            { "Altura", "Altura", "Height" }, { "Condicao", "Condição física", "Condition" },
            { "Ritmo", "Ritmo de jogo", "Sharpness" }, { "Cansaco", "Cansaço acumulado", "Fatigue" }
        };

        public static readonly string[] MenorMelhor = { "InjuryProneness", "Dirtiness", "Controversy" };

        public static readonly string[] Temas = { "Condução e drible", "Movimentação", "Passe e cruzamento", "Chute", "Defesa e atitude" };

        public static readonly int[][] DoTema =
        {
            new[] { 0, 1, 2, 51, 52, 35, 46, 27, 28, 29, 12, 30, 44, 60, 34 },
            new[] { 5, 33, 4, 54, 3, 31, 13, 19, 18, 40, 39, 57, 58 },
            new[] { 6, 43, 7, 25, 20, 47, 22, 24, 59, 55, 26, 32, 50 },
            new[] { 8, 56, 9, 10, 11, 14, 42, 36, 45, 23, 21 },
            new[] { 15, 37, 38, 16, 17, 41 }
        };

        public static readonly int[,] Opostas =
        {
            { 5, 33 }, { 5, 19 }, { 4, 33 }, { 4, 54 }, { 3, 31 }, { 6, 43 }, { 6, 7 }, { 6, 47 }, { 7, 25 }, { 8, 56 }, { 8, 24 }, { 9, 10 },
            { 37, 38 }, { 51, 52 }, { 0, 1 }, { 0, 2 }, { 1, 2 }, { 0, 39 }, { 1, 39 }, { 0, 57 }, { 1, 58 }, { 39, 57 }, { 39, 58 }, { 28, 29 }
        };

        public static readonly string[] TitulosDaComissao = { "TREINO", "PESSOAL", "CONHECIMENTO E SAÚDE" };

        public static readonly string[][,] DaComissao =
        {
            new[,] { { "Attacking", "Ataque" }, { "Defending", "Defesa" }, { "Possession", "Posse de bola" }, { "Tactical", "Tático" }, { "Technical", "Técnico" },
                     { "SetPieces", "Bolas paradas" }, { "GoalkeepingCoaching", "Goleiros" }, { "CoachingFitness", "Preparo físico" } },
            new[,] { { "Authority", "Autoridade" }, { "Determination", "Determinação" }, { "Motivating", "Motivação" }, { "PeopleManagement", "Gestão de pessoas" },
                     { "WorkingWithYoungster", "Trabalho com jovens" }, { "Adaptability", "Adaptabilidade" } },
            new[,] { { "JudgingPlayerAbility", "Avaliar capacidade" }, { "JudgingPlayerPotential", "Avaliar potencial" }, { "JudgingStaffAbility", "Avaliar comissão" },
                     { "TacticalKnowledge", "Conhec. tático" }, { "AnalysingData", "Análise de dados" }, { "Negotiating", "Negociação" },
                     { "Physiotherapy", "Fisioterapia" }, { "SportsScience", "Ciência do esporte" } }
        };

        public static readonly string[,] Dinheiro =
        {
            { "Saldo", "Saldo do clube", "OverallBalance" },
            { "Verba", "Verba de transferências", "TransferBudget" },
            { "Folha", "Folha salarial por mês", "WageBudget" }
        };

        public static readonly string[,] Instalacoes =
        {
            { "Treino", "Centro de treinamento" }, { "Base", "Instalações da base" }, { "Jovens", "Treinadores da base" },
            { "Recrutamento", "Captação de jovens" }, { "Comercial", "Instalações comerciais" }
        };
    }
}
