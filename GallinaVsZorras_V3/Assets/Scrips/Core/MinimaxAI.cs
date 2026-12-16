using System.Collections.Generic;
using UnityEngine;

namespace LabSW.Core
{
    public struct AIMove
    {
        public Vector2Int From;
        public Vector2Int To;
        public bool IsValid;

        public AIMove(Vector2Int from, Vector2Int to)
        {
            From = from;
            To = to;
            IsValid = true;
        }
    }

    public static class MinimaxAI
    {
        private const int WinScore = 100000;

        public static AIMove GetBestMove(BoardState state, Team aiTeam, int depth)
        {
            if (state == null) return default;

            int searchDepth = Mathf.Max(1, depth);
            List<AIMove> rootMoves = GenerateOrderedMoves(state, aiTeam);
            if (rootMoves.Count == 0) return default;

            bool maximizingChicken = (aiTeam == Team.Gallina);
            AIMove bestMove = rootMoves[0];
            int bestScore = maximizingChicken ? int.MinValue : int.MaxValue;
            int alpha = int.MinValue;
            int beta = int.MaxValue;

            for (int i = 0; i < rootMoves.Count; i++)
            {
                AIMove move = rootMoves[i];
                BoardState next = state.Clone();
                next.ExecuteMove(move.From.x, move.From.y, move.To.x, move.To.y);

                Team nextTurn = (aiTeam == Team.Gallina) ? Team.Zorras : Team.Gallina;
                int score = AlphaBeta(next, searchDepth - 1, alpha, beta, nextTurn);

                if (maximizingChicken)
                {
                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestMove = move;
                    }
                    if (bestScore > alpha) alpha = bestScore;
                }
                else
                {
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestMove = move;
                    }
                    if (bestScore < beta) beta = bestScore;
                }
            }

            return bestMove;
        }

        private static int AlphaBeta(BoardState state, int depth, int alpha, int beta, Team turn)
        {
            Vector2Int chickenPos = state.GetChickenPosition();
            if (state.IsStarVisible && chickenPos == state.StarTargetCell)
            {
                return WinScore + depth;
            }

            List<AIMove> legalMoves = GenerateOrderedMoves(state, turn);

            if (legalMoves.Count == 0)
            {
                return (turn == Team.Gallina) ? -(WinScore + depth) : (WinScore + depth);
            }

            if (depth <= 0)
            {
                return Evaluate(state);
            }

            if (turn == Team.Gallina)
            {
                int maxEval = int.MinValue;
                for (int i = 0; i < legalMoves.Count; i++)
                {
                    AIMove m = legalMoves[i];
                    BoardState next = state.Clone();
                    next.ExecuteMove(m.From.x, m.From.y, m.To.x, m.To.y);

                    int eval = AlphaBeta(next, depth - 1, alpha, beta, Team.Zorras);
                    if (eval > maxEval) maxEval = eval;
                    if (eval > alpha) alpha = eval;
                    if (beta <= alpha) break;
                }
                return maxEval;
            }
            else
            {
                int minEval = int.MaxValue;
                for (int i = 0; i < legalMoves.Count; i++)
                {
                    AIMove m = legalMoves[i];
                    BoardState next = state.Clone();
                    next.ExecuteMove(m.From.x, m.From.y, m.To.x, m.To.y);

                    int eval = AlphaBeta(next, depth - 1, alpha, beta, Team.Gallina);
                    if (eval < minEval) minEval = eval;
                    if (eval < beta) beta = eval;
                    if (beta <= alpha) break;
                }
                return minEval;
            }
        }

        private static int Evaluate(BoardState state)
        {
            Vector2Int chickenPos = state.GetChickenPosition();
            if (chickenPos.x < 0) return -WinScore;

            if (state.IsStarVisible && chickenPos == state.StarTargetCell)
            {
                return WinScore;
            }

            List<Vector2Int> foxes = new List<Vector2Int>(4);
            int minFoxY = int.MaxValue;
            int maxFoxY = int.MinValue;
            int sumFoxY = 0;

            for (int x = 0; x < BoardState.BoardSize; x++)
            {
                for (int y = 0; y < BoardState.BoardSize; y++)
                {
                    if (state.GetCell(x, y) == CellState.Fox)
                    {
                        foxes.Add(new Vector2Int(x, y));
                        if (y < minFoxY) minFoxY = y;
                        if (y > maxFoxY) maxFoxY = y;
                        sumFoxY += y;
                    }
                }
            }

            if (foxes.Count == 0) return WinScore;

            int score = 0;

            Vector2Int goal = state.IsStarVisible ? state.StarTargetCell : new Vector2Int(chickenPos.x, 0);
            int distToGoal = Mathf.Abs(chickenPos.y - goal.y) + Mathf.Abs(chickenPos.x - goal.x);
            score += (7 - chickenPos.y) * 35;
            score -= distToGoal * 15;

            if (chickenPos.y < minFoxY)
            {
                score += 6000 + (minFoxY - chickenPos.y) * 400;
            }
            else if (chickenPos.y == minFoxY)
            {
                score += 350;
            }

            int chickenMoves = MoveValidator.GetLegalDestinations(state, chickenPos).Count;
            score += chickenMoves * 45;
            if (chickenMoves <= 1) score -= 220;

            int verticalSpread = maxFoxY - minFoxY;
            if (verticalSpread > 1)
            {
                score += (verticalSpread - 1) * 180;
            }
            else
            {
                score -= 90;
            }

            score -= minFoxY * 55;
            score -= sumFoxY * 10;

            foxes.Sort((a, b) => a.x.CompareTo(b.x));
            for (int i = 0; i < foxes.Count - 1; i++)
            {
                int dx = foxes[i + 1].x - foxes[i].x;
                int dy = Mathf.Abs(foxes[i + 1].y - foxes[i].y);

                if (dx == 2 && dy <= 1)
                {
                    score -= 35;
                }
                else if (dx >= 4)
                {
                    score += (dx - 2) * 70;
                }
            }

            if (foxes[0].x >= 3) score += 80;
            if (foxes[foxes.Count - 1].x <= 4) score += 80;

            return score;
        }

        private static List<AIMove> GenerateOrderedMoves(BoardState state, Team turn)
        {
            List<AIMove> moves = new List<AIMove>(12);

            if (turn == Team.Gallina)
            {
                Vector2Int chickenPos = state.GetChickenPosition();
                if (chickenPos.x >= 0)
                {
                    List<Vector2Int> dests = MoveValidator.GetLegalDestinations(state, chickenPos);
                    for (int i = 0; i < dests.Count; i++)
                    {
                        moves.Add(new AIMove(chickenPos, dests[i]));
                    }
                    moves.Sort((a, b) => a.To.y.CompareTo(b.To.y));
                }
            }
            else
            {
                for (int x = 0; x < BoardState.BoardSize; x++)
                {
                    for (int y = 0; y < BoardState.BoardSize; y++)
                    {
                        if (state.GetCell(x, y) != CellState.Fox) continue;

                        Vector2Int from = new Vector2Int(x, y);
                        List<Vector2Int> dests = MoveValidator.GetLegalDestinations(state, from);
                        for (int i = 0; i < dests.Count; i++)
                        {
                            moves.Add(new AIMove(from, dests[i]));
                        }
                    }
                }

                moves.Sort((a, b) =>
                {
                    int cmpY = a.From.y.CompareTo(b.From.y);
                    if (cmpY != 0) return cmpY;

                    float centerA = Mathf.Abs(a.To.x - 3.5f);
                    float centerB = Mathf.Abs(b.To.x - 3.5f);
                    return centerA.CompareTo(centerB);
                });
            }

            return moves;
        }
    }
}