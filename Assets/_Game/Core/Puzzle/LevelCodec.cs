using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PrismPulse.Core.Board;
using PrismPulse.Core.Light;

namespace PrismPulse.Core.Puzzle
{
    /// <summary>
    /// One text line per level: id|chapter|number|tag|difficulty|WIDTHxHEIGHT|rows|solution.
    /// Rows are split by "/", cells by spaces. A cell is "." (empty) or a kind letter, then in any order
    /// a rotation digit, a colour letter (r g b y m c w), "&amp;n" for a fibre pair, "*" if it may be turned,
    /// and "_" if it stands on a socket. A lone "_" is an empty socket.
    /// Kinds: # wall, L lamp, T crystal, M mirror, I flat mirror, G glass filter, P prism,
    /// D dichroic, B wedge (bends), O fibre. Solution moves: "t12" turns cell 12, "c3>15" carries 3 to 15.
    /// </summary>
    public static class LevelCodec
    {
        private const string Kinds = ".#LTMI\0GPDBO"; // by PieceKind; 6 is not used
        private const string Colors = "-rgybmcw";

        public static string Write(LevelData level)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            var sb = new StringBuilder(256);
            sb.Append(level.Id).Append('|').Append(level.Chapter).Append('|').Append(level.Number).Append('|')
              .Append(level.Tag).Append('|').Append(level.Difficulty.ToString("0.0", CultureInfo.InvariantCulture)).Append('|')
              .Append(level.Start.Width).Append('x').Append(level.Start.Height).Append('|');
            WriteBoard(level.Start, sb, "/");
            sb.Append('|');
            for (int i = 0; i < level.Solution.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                var m = level.Solution[i];
                if (m.Kind == MoveKind.Turn) sb.Append('t').Append(m.From);
                else sb.Append('c').Append(m.From).Append('>').Append(m.To);
            }
            return sb.ToString();
        }

        /// <summary>Just the cells, rows split by the given separator.</summary>
        public static void WriteBoard(BoardState board, StringBuilder sb, string rowSeparator)
        {
            for (int i = 0; i < board.Count; i++)
            {
                if (i > 0) sb.Append(board.Col(i) == 0 ? rowSeparator : " ");
                var c = board.Cells[i];
                if (c.IsEmpty)
                {
                    sb.Append(board.Sockets[i] ? '_' : '.');
                    continue;
                }
                sb.Append(Kinds[(int)c.Kind]);
                if (OpticCatalog.Period(c.Kind) > 1) sb.Append((char)('0' + c.Rotation));
                if (c.Color != LightColor.None) sb.Append(Colors[(int)c.Color]);
                if (c.Link != 0) sb.Append('&').Append(c.Link);
                if (c.CanTurn) sb.Append('*');
                if (board.Sockets[i]) sb.Append('_');
            }
        }

        public static LevelData Read(string line)
        {
            if (line == null) throw new ArgumentNullException(nameof(line));
            var parts = line.Trim().Split('|');
            if (parts.Length != 8) throw new FormatException("A level needs 8 fields: " + line);
            var size = parts[5].Split('x');
            var level = new LevelData
            {
                Id = parts[0],
                Chapter = Int(parts[1]),
                Number = Int(parts[2]),
                Tag = parts[3],
                Difficulty = float.Parse(parts[4], NumberStyles.Float, CultureInfo.InvariantCulture),
                Start = ReadBoard(Int(size[0]), Int(size[1]), parts[6])
            };
            var moves = parts[7].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            level.Solution = new Move[moves.Length];
            for (int i = 0; i < moves.Length; i++)
            {
                if (moves[i][0] == 't') level.Solution[i] = Move.Turn(Int(moves[i].Substring(1)));
                else if (moves[i][0] == 'c')
                {
                    int arrow = moves[i].IndexOf('>');
                    level.Solution[i] = Move.Carry(Int(moves[i].Substring(1, arrow - 1)), Int(moves[i].Substring(arrow + 1)));
                }
                else throw new FormatException("Unknown move " + moves[i]);
            }
            level.Par = moves.Length;
            return level;
        }

        public static BoardState ReadBoard(int width, int height, string rows)
        {
            var board = new BoardState(width, height);
            var cells = rows.Split(new[] { ' ', '/', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (cells.Length != board.Count) throw new FormatException($"Expected {board.Count} cells, found {cells.Length}");
            for (int i = 0; i < cells.Length; i++)
            {
                string t = cells[i];
                if (t == ".") continue;
                if (t == "_") { board.Sockets[i] = true; continue; }
                int kind = Kinds.IndexOf(t[0]);
                if (kind < 1) throw new FormatException("Unknown cell " + t);
                var c = new Cell { Kind = (PieceKind)kind };
                for (int k = 1; k < t.Length; k++)
                {
                    char ch = t[k];
                    if (ch >= '0' && ch <= '3') c.Rotation = (byte)(ch - '0');
                    else if (ch == '*') c.CanTurn = true;
                    else if (ch == '_') board.Sockets[i] = true;
                    else if (ch == '&')
                    {
                        int link = 0;
                        while (k + 1 < t.Length && t[k + 1] >= '0' && t[k + 1] <= '9') link = link * 10 + (t[++k] - '0');
                        c.Link = (byte)link;
                    }
                    else
                    {
                        int color = Colors.IndexOf(ch);
                        if (color < 1) throw new FormatException("Unknown cell " + t);
                        c.Color = (LightColor)color;
                    }
                }
                if (c.Rotation >= OpticCatalog.Period(c.Kind)) throw new FormatException("Rotation out of range: " + t);
                board.Cells[i] = c;
            }
            return board;
        }

        /// <summary>Every level in a file. Blank lines and lines starting with "//" are skipped.</summary>
        public static List<LevelData> ReadAll(string text)
        {
            var levels = new List<LevelData>();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim().TrimStart('\uFEFF');
                if (line.Length == 0 || line.StartsWith("//", StringComparison.Ordinal)) continue;
                levels.Add(Read(line));
            }
            return levels;
        }

        private static int Int(string s) => int.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture);
    }
}
