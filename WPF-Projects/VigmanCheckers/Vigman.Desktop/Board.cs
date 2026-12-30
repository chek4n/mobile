using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Vigman.Core;

namespace Vigman.Desktop;

public partial class MainWindow
{
    private static readonly Brush Dark = new SolidColorBrush(Color.FromRgb(173, 119, 85));
    private static readonly Brush Light = new SolidColorBrush(Color.FromRgb(236, 213, 174));

    private void CreateBoard()
    {
        foreach (Square s in Game.Squares())
        {
            Border cell = new Border { Background = s.Dark ? Dark : Light };
            cell.MouseLeftButtonDown += (_, _) => ClickSquare(s);
            Cells.Children.Add(cell);
        }
        for (int i = 0; i < 8; i++)
        {
            string letter = ((char)('a' + i)).ToString();
            string number = (8 - i).ToString();
            int center = 62 + i * 80;
            LabelAt(letter, center, 11);
            LabelAt(letter, center, 673);
            LabelAt(number, 11, center);
            LabelAt(number, 673, center);
        }
    }

    private void LabelAt(string text, int x, int y)
    {
        TextBlock label = new TextBlock { Text = text, Width = 22, TextAlignment = TextAlignment.Center,
            FontSize = 15, Foreground = Brushes.AntiqueWhite, FontWeight = FontWeights.SemiBold };
        Canvas.SetLeft(label, x - 11);
        Canvas.SetTop(label, y - 12);
        Labels.Children.Add(label);
    }

    private void DrawBoard(Game game, List<Step> options)
    {
        string? last = game.History.LastOrDefault()?.Text;
        bool onlyCaptures = options.All(step => step.Victim != null);
        foreach (Square s in Game.Squares())
        {
            Border cell = (Border)Cells.Children[s.Row * 8 + s.Col];
            bool available = options.Any(step => step.From == s);
            bool destination = options.Any(step => step.From == selected && step.To == s);
            cell.Cursor = available || destination ? Cursors.Hand : Cursors.Arrow;
            cell.Background = s.Dark ? Dark : Light;
            cell.BorderThickness = new Thickness(0);
            cell.Child = null;

            if (last != null && (last[..2] == s.ToString() || last[^2..] == s.ToString()))
                cell.Background = new SolidColorBrush(Color.FromRgb(237, 191, 99));
            if (selected == s) cell.Background = new SolidColorBrush(Color.FromRgb(146, 196, 156));
            if (onlyCaptures && available && selected == null)
            {
                cell.BorderBrush = Brushes.DarkGreen;
                cell.BorderThickness = new Thickness(4);
            }
            if (destination)
                cell.Child = new Ellipse { Width = 23, Height = 23, Stroke = Brushes.White, StrokeThickness = 2, Fill = Brushes.DarkGreen };
            if (game.At(s) is Piece piece)
            {
                cell.Child = DrawPiece(piece);
                if (game.IsTaken(s)) cell.Child.Opacity = .35;
            }
        }
    }

    private static Grid DrawPiece(Piece piece)
    {
        bool white = piece.Color == Side.White;
        Grid checker = new Grid();
        Brush edge = white ? Brushes.Peru : Brushes.Black;
        Brush face = new SolidColorBrush(white ? Color.FromRgb(255, 249, 232) : Color.FromRgb(39, 43, 45));
        void Disc(double size, Brush fill, Brush line, int y) => checker.Children.Add(new Ellipse
        {
            Width = size, Height = size, Fill = fill, Stroke = line, StrokeThickness = 1.5,
            RenderTransform = new TranslateTransform(0, y)
        });
        Disc(60, edge, edge, 2);
        Disc(60, face, edge, -2);
        Disc(45, Brushes.Transparent, white ? Brushes.Tan : Brushes.DimGray, -2);
        if (piece.King)
            checker.Children.Add(new TextBlock { Text = "Д", FontSize = 30, FontWeight = FontWeights.Bold,
                Foreground = white ? Brushes.Black : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        return checker;
    }
}
