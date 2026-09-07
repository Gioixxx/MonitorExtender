using System.Text;

namespace MonitorExtender.Server;

/// <summary>
/// Registro dei messaggi.
///
/// Avviato dall'icona vicino all'orologio il programma non ha una console: quello che prima
/// finiva a schermo deve restare leggibile da qualche parte, altrimenti diagnosticare un
/// problema diventa impossibile. La scrittura su console resta comunque, perche' con
/// `--console` il server si comporta come prima.
///
/// Due accorgimenti che sembrano dettagli ma decidono se il registro serve a qualcosa:
/// il file resta aperto (riaprirlo a ogni riga costava quattro operazioni di filesystem per
/// messaggio, anche dal thread di cattura), e i messaggi identici che si ripetono vengono
/// contati invece che riscritti. Senza il conteggio, un errore che si ripresenta cinque volte
/// al secondo riempie il megabyte di rotazione in pochi minuti e cancella proprio la parte di
/// registro che spiegava come si era arrivati fin li'.
/// </summary>
public static class Log
{
    private const long MaxBytes = 1024 * 1024;
    private const long DedupWindowMs = 5000;
    private const long RotateRetryMs = 60_000;

    private static readonly object Gate = new();

    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonitorExtender");

    // Non si chiama Path: nasconderebbe System.IO.Path in tutta la classe.
    public static string FilePath { get; } = Path.Combine(Folder, "server.log");

    private static StreamWriter? _writer;
    private static long _written;
    private static long _nextRotateTicks;
    private static string? _lastMessage;
    private static long _lastMessageTicks;
    private static int _repeats;

    public static void Write(string message)
    {
        lock (Gate)
        {
            var now = Environment.TickCount64;

            if (message == _lastMessage && now - _lastMessageTicks < DedupWindowMs)
            {
                // Stesso messaggio, poco fa: si conta e basta. Il riepilogo esce con la
                // prossima riga diversa.
                _repeats++;
                _lastMessageTicks = now;
                return;
            }

            if (_repeats > 0)
            {
                Emit($"    ↑ ripetuto altre {_repeats} volte");
                _repeats = 0;
            }

            _lastMessage = message;
            _lastMessageTicks = now;
            Emit(message);
        }
    }

    private static void Emit(string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss} {message}";
        Console.WriteLine(line);

        try
        {
            var writer = _writer ??= Open();
            writer.WriteLine(line);
            _written += line.Length + Environment.NewLine.Length;
            if (_written >= MaxBytes && Environment.TickCount64 >= _nextRotateTicks) Rotate();
        }
        catch (IOException)
        {
            // Il registro e' un servizio accessorio: se il disco e' pieno o il file e'
            // bloccato, il server continua a funzionare.
            Close();
        }
        catch (UnauthorizedAccessException)
        {
            Close();
        }
    }

    private static StreamWriter Open()
    {
        Directory.CreateDirectory(Folder);
        var existing = new FileInfo(FilePath);
        _written = existing.Exists ? existing.Length : 0;

        // Condivisione esplicita: `--probe` e `--compare` si lanciano mentre il server gira, e
        // scrivono anche loro qui. Con l'apertura predefinita di StreamWriter il secondo
        // processo troverebbe il file bloccato e resterebbe senza registro. Le righe sono
        // brevi e il flush e' immediato, quindi in append non si spezzano a vicenda; Delete
        // nella condivisione serve perche' la rotazione di un processo non blocchi l'altro.
        var stream = new FileStream(FilePath, FileMode.Append, FileAccess.Write,
            FileShare.ReadWrite | FileShare.Delete);

        // UTF-8 senza BOM: il file viene letto anche da script e da `Get-Content`, e un BOM
        // in mezzo a una rotazione confonde entrambi.
        return new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
    }

    /// <summary>Un solo giro di rotazione: il file corrente diventa .1, il precedente si perde.</summary>
    private static void Rotate()
    {
        Close();

        try
        {
            var previous = FilePath + ".1";
            File.Delete(previous);
            File.Move(FilePath, previous);
        }
        catch (IOException)
        {
            // Un altro processo tiene ancora il file. Riaprendolo si rilegge la sua lunghezza
            // vera, che e' ancora sopra la soglia: senza questa pausa si ritenterebbe la
            // rotazione a ogni singola riga scritta.
            _nextRotateTicks = Environment.TickCount64 + RotateRetryMs;
        }

        _writer = Open();
    }

    private static void Close()
    {
        try { _writer?.Dispose(); } catch (IOException) { /* si perde comunque */ }
        _writer = null;
        _written = 0;
    }
}
