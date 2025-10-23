using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;





namespace WordSearchMaker
{
    public enum Direction
    {
        Right, Left, Down, Up, DownRight, DownLeft, UpRight, UpLeft
    }

    public sealed class WordPlacement
    {
        public string Word { get; }
        public List<(int r, int c)> Cells { get; }

        public WordPlacement(string word, List<(int r, int c)> cells)
        {
            Word = word;
            Cells = cells;
        }
    }

    public sealed class WordSearchGenerator
    {
        private readonly int _rows;
        private readonly int _cols;
        private readonly char[,] _grid;
        private readonly Random _rng;
        private readonly HashSet<Direction> _allowedDirections;
        private readonly List<WordPlacement> _placements = new();

        
        private const char Empty = '.';

        public WordSearchGenerator(int rows, int cols, IEnumerable<Direction> allowedDirections, int? seed = null)
        {
            if (rows <= 0 || cols <= 0) throw new ArgumentOutOfRangeException("Grid size must be positive.");

            _rows = rows;
            _cols = cols;
            _grid = new char[rows, cols];
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
            _allowedDirections = allowedDirections?.ToHashSet() ?? new HashSet<Direction>(Enum.GetValues<Direction>());

            
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    _grid[r, c] = Empty;
        }

        public IReadOnlyList<WordPlacement> Placements => _placements;

        public void Generate(IEnumerable<string> rawWords, int maxAttemptsPerWord = 1000, bool allowReverse = true)
        {
            var words = NormalizeWords(rawWords)
                .OrderByDescending(w => w.Length) // place longer words first
                .ToList();

            foreach (var originalWord in words)
            {
                var word = allowReverse && _rng.Next(2) == 0
                    ? Reverse(originalWord)
                    : originalWord;

                bool placed = TryPlaceWord(word, maxAttemptsPerWord);
                if (!placed)
                {
                    throw new InvalidOperationException(
                        $"Could not place \"{originalWord}\" in the grid. " +
                        $"Try increasing grid size or reducing allowed directions.");
                }
            }

            FillEmptiesWithRandomLetters();
        }

        private static IEnumerable<string> NormalizeWords(IEnumerable<string> words)
        {
            foreach (var w in words ?? Enumerable.Empty<string>())
            {
                
                var letters = new string(w.Where(char.IsLetter).ToArray()).ToUpperInvariant();
                if (!string.IsNullOrWhiteSpace(letters))
                    yield return letters;
            }
        }

        private static string Reverse(string s)
        {
            var arr = s.ToCharArray();
            Array.Reverse(arr);
            return new string(arr);
        }

        private bool TryPlaceWord(string word, int maxAttempts)
        {
            // Precompute direction deltas
            var dirDeltas = _allowedDirections.Select(d => (d, Delta(d))).ToArray();

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                // Pick a random direction and a random start cell
                var (dir, (dr, dc)) = dirDeltas[_rng.Next(dirDeltas.Length)];

                // Derive feasible start range so the word fits within bounds
                int minR = dr < 0 ? word.Length - 1 : 0;
                int maxR = dr > 0 ? _rows - word.Length : _rows - 1;

                int minC = dc < 0 ? word.Length - 1 : 0;
                int maxC = dc > 0 ? _cols - word.Length : _cols - 1;

                if (minR > maxR || minC > maxC) // direction can't fit the word
                    continue;

                int r0 = _rng.Next(minR, maxR + 1);
                int c0 = _rng.Next(minC, maxC + 1);

                if (CanPlace(word, r0, c0, dr, dc))
                {
                    Place(word, r0, c0, dr, dc);
                    return true;
                }
            }

            return false;
        }

        private static (int dr, int dc) Delta(Direction dir) => dir switch
        {
            Direction.Right => (0, 1),
            Direction.Left => (0, -1),
            Direction.Down => (1, 0),
            Direction.Up => (-1, 0),
            Direction.DownRight => (1, 1),
            Direction.DownLeft => (1, -1),
            Direction.UpRight => (-1, 1),
            Direction.UpLeft => (-1, -1),
            _ => (0, 0)
        };

        private bool CanPlace(string word, int r, int c, int dr, int dc)
        {
            for (int i = 0; i < word.Length; i++)
            {
                int rr = r + i * dr;
                int cc = c + i * dc;

                if (rr < 0 || rr >= _rows || cc < 0 || cc >= _cols)
                    return false;

                char cell = _grid[rr, cc];
                if (cell != Empty && cell != word[i])
                    return false;
            }
            return true;
        }

        private void Place(string word, int r, int c, int dr, int dc)
        {
            var cells = new List<(int r, int c)>(word.Length);
            for (int i = 0; i < word.Length; i++)
            {
                int rr = r + i * dr;
                int cc = c + i * dc;
                _grid[rr, cc] = word[i];
                cells.Add((rr, cc));
            }
            _placements.Add(new WordPlacement(word, cells));
        }

        private void FillEmptiesWithRandomLetters()
        {
            for (int r = 0; r < _rows; r++)
            {
                for (int c = 0; c < _cols; c++)
                {
                    if (_grid[r, c] == Empty)
                    {
                        _grid[r, c] = (char)('A' + _rng.Next(26));
                    }
                }
            }
        }

        public string RenderPuzzle(bool withSpaces = true)
        {
            return RenderGrid(_grid, null, withSpaces);
        }

        public string RenderSolution(bool withSpaces = true)
        {
            // Highlight solution by lowercasing placed letters (visual cue),
            // leaving fillers uppercase. You could choose other styles.
            var solved = (char[,])_grid.Clone();
            var mark = new bool[_rows, _cols];

            foreach (var p in _placements)
                foreach (var (r, c) in p.Cells)
                    mark[r, c] = true;

            for (int r = 0; r < _rows; r++)
                for (int c = 0; c < _cols; c++)
                    if (mark[r, c]) solved[r, c] = char.ToLowerInvariant(solved[r, c]);

            return RenderGrid(solved, mark, withSpaces);
        }

        private string RenderGrid(char[,] grid, bool[,]? mark, bool withSpaces)
        {
            var sb = new StringBuilder();

            for (int r = 0; r < _rows; r++)
            {
                for (int c = 0; c < _cols; c++)
                {
                    char ch = grid[r, c];
                    if (withSpaces) sb.Append(ch).Append(' ');
                    else sb.Append(ch);
                }
                if (withSpaces) sb.Length--; // trim trailing space
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }

    public static class Program
    {
        public static void Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("=== Word Search Maker ===");

            // 1) Choose grid size
            int rows = ReadInt("Rows (e.g., 12): ", 12, 5, 50);
            int cols = ReadInt("Cols (e.g., 12): ", 12, 5, 50);

            // 2) Choose difficulty (which directions are allowed)
            Console.WriteLine("\nDifficulty options:");
            Console.WriteLine("1) Easy (Right, Down)");
            Console.WriteLine("2) Medium (Right, Left, Down, Up)");
            Console.WriteLine("3) Hard (All directions incl. diagonals)");
            int diff = ReadInt("Choose 1-3: ", 2, 1, 3);

            var directions = diff switch
            {
                1 => new[] { Direction.Right, Direction.Down },
                2 => new[] { Direction.Right, Direction.Left, Direction.Down, Direction.Up },
                _ => Enum.GetValues<Direction>() // Hard = all 8 directions
            };

            // 3) Collect words from user
            Console.WriteLine("\nEnter your words (one per line). Blank line to finish:");
            var words = new List<string>();
            while (true)
            {
                var line = Console.ReadLine() ?? "";
                if (string.IsNullOrWhiteSpace(line)) break;
                words.Add(line.Trim());
            }

            if (words.Count == 0)
            {
                Console.WriteLine("No words entered. Exiting.");
                return;
            }

            // 4) Generate
            Console.WriteLine("\nGenerating puzzle...");
            try
            {
                var generator = new WordSearchGenerator(rows, cols, directions);
                generator.Generate(words, maxAttemptsPerWord: 2000, allowReverse: true);

                string puzzle = generator.RenderPuzzle(withSpaces: true);
                string solution = generator.RenderSolution(withSpaces: true);

                Console.WriteLine("\n--- PUZZLE ---");
                Console.WriteLine(puzzle);
                Console.WriteLine("Find these words:");
                foreach (var w in words.Select(w => new string(w.Where(char.IsLetter).ToArray()).ToUpperInvariant()))
                    Console.WriteLine(" - " + w);

                Console.WriteLine("\n--- SOLUTION (letters in words are lowercase) ---");
                Console.WriteLine(solution);

                // 5) Offer to save
                Console.Write("Save to files? (y/n): ");
                var save = Console.ReadLine()?.Trim().ToLowerInvariant();

                if (save == "y" || save == "yes")
                {
                    // Create an easy-to-access folder in Documents
                    string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    string folder = Path.Combine(documents, "WordSearchPuzzles");

                    // Create the folder if it doesn't exist
                    Directory.CreateDirectory(folder);

                    // Timestamp the filenames
                    string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    string puzzlePath = Path.Combine(folder, $"WordSearch_{timestamp}.txt");
                    string solutionPath = Path.Combine(folder, $"WordSearch_{timestamp}_Solution.txt");

                    // Write files
                    File.WriteAllText(puzzlePath,
                        $"WORD SEARCH ({rows}x{cols})\n\n{puzzle}\nWORDS:\n{string.Join(Environment.NewLine, words)}\n");
                    File.WriteAllText(solutionPath, $"SOLUTION\n\n{solution}\n");

                    // Confirm to the user
                    Console.WriteLine("\n✅ Your puzzle has been saved!");
                    Console.WriteLine($"📁 Folder: {folder}");
                    Console.WriteLine($"🧩 Puzzle: {Path.GetFileName(puzzlePath)}");
                    Console.WriteLine($"💡 Solution: {Path.GetFileName(solutionPath)}");

                    Console.WriteLine("\nAll done!");

                    System.Diagnostics.Process.Start("explorer.exe", folder);
                }

            }







            catch (Exception ex)
            {
                Console.WriteLine($"Failed to generate puzzle: {ex.Message}");
            }

            

              
        }

        private static int ReadInt(string prompt, int @default, int min, int max)
        {
            while (true)
            {
                Console.Write(prompt);
                var s = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(s)) return @default;
                if (int.TryParse(s, out var val) && val >= min && val <= max) return val;
                Console.WriteLine($"Please enter a number between {min} and {max}.");
            }
        }
    }
}
   

