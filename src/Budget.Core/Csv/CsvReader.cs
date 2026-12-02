using System.Text;

namespace Budget.Core.Csv;

/// <summary>Chyba ve struktuře CSV (neukončené uvozovky apod.) s číslem řádku.</summary>
public sealed class CsvFormatException(int line, string message) : Exception($"Řádek {line}: {message}")
{
    public int Line { get; } = line;
}

/// <summary>Jeden záznam CSV a číslo řádku v souboru, kde začíná (záznam může mít víc řádků).</summary>
public sealed record CsvRecord(int Line, IReadOnlyList<string> Fields);

/// <summary>
/// Čtení a zápis CSV podle RFC 4180: pole v uvozovkách smí obsahovat oddělovač, konec řádku
/// i zdvojené uvozovky (""). Zvládá CRLF, LF i samotné CR a BOM na začátku.
/// </summary>
public static class CsvCodec
{
    /// <summary>
    /// Odhadne oddělovač podle první řádky: český Excel používá středník (desetinná čárka),
    /// jinde čárku. Rozhoduje, kterého znaku je mimo uvozovky víc.
    /// </summary>
    public static char DetectSeparator(string text)
    {
        int semicolons = 0, commas = 0, tabs = 0;
        var quoted = false;
        foreach (var c in text)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }
            else if (!quoted && c is '\n' or '\r')
            {
                break;
            }
            else if (!quoted)
            {
                switch (c)
                {
                    case ';': semicolons++; break;
                    case ',': commas++; break;
                    case '\t': tabs++; break;
                }
            }
        }

        if (tabs > semicolons && tabs > commas)
        {
            return '\t';
        }

        return commas > semicolons ? ',' : ';';
    }

    public static IReadOnlyList<CsvRecord> Parse(string text, char? separator = null)
    {
        if (text.Length > 0 && text[0] == '﻿')
        {
            text = text[1..];
        }

        var sep = separator ?? DetectSeparator(text);
        var records = new List<CsvRecord>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var line = 1;
        var recordLine = 1;
        var i = 0;
        var inQuotes = false;
        var fieldWasQuoted = false;
        var quoteLine = 0;

        void EndField()
        {
            fields.Add(fieldWasQuoted ? field.ToString() : field.ToString().Trim());
            field.Clear();
            fieldWasQuoted = false;
        }

        void EndRecord()
        {
            EndField();
            // úplně prázdné řádky se přeskočí
            if (fields.Count > 1 || fields[0].Length > 0)
            {
                records.Add(new CsvRecord(recordLine, fields.ToArray()));
            }

            fields.Clear();
        }

        while (i < text.Length)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i += 2;
                        continue;
                    }

                    inQuotes = false;
                    i++;
                    // za uzavírací uvozovkou smí být jen mezery a pak oddělovač nebo konec řádku
                    while (i < text.Length && text[i] == ' ')
                    {
                        i++;
                    }

                    if (i < text.Length && text[i] != sep && text[i] != '\r' && text[i] != '\n')
                    {
                        throw new CsvFormatException(line, "za uzavírací uvozovkou následuje další text");
                    }

                    continue;
                }

                if (c == '\n' || (c == '\r' && (i + 1 >= text.Length || text[i + 1] != '\n')))
                {
                    line++;
                }

                field.Append(c);
                i++;
                continue;
            }

            if (c == '"' && field.ToString().Trim().Length == 0)
            {
                field.Clear();
                inQuotes = true;
                fieldWasQuoted = true;
                quoteLine = line;
                i++;
            }
            else if (c == sep)
            {
                EndField();
                i++;
            }
            else if (c is '\r' or '\n')
            {
                EndRecord();
                i += c == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? 2 : 1;
                line++;
                recordLine = line;
            }
            else
            {
                field.Append(c);
                i++;
            }
        }

        if (inQuotes)
        {
            throw new CsvFormatException(quoteLine, "neukončené uvozovky");
        }

        if (field.Length > 0 || fields.Count > 0 || fieldWasQuoted)
        {
            EndRecord();
        }

        return records;
    }

    /// <summary>Zapíše záznamy; pole s oddělovačem, uvozovkou, koncem řádku nebo okrajovou mezerou dá do uvozovek.</summary>
    public static string Write(IEnumerable<IReadOnlyList<string>> rows, char separator = ';')
    {
        var sb = new StringBuilder();
        foreach (var row in rows)
        {
            for (var i = 0; i < row.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(separator);
                }

                sb.Append(Escape(row[i], separator));
            }

            sb.Append("\r\n");
        }

        return sb.ToString();
    }

    public static string Escape(string value, char separator = ';')
    {
        // okrajové bílé znaky by čtení u neuvozovaného pole ořízlo
        var needsQuotes = value.Length > 0 && (char.IsWhiteSpace(value[0]) || char.IsWhiteSpace(value[^1]))
            || value.AsSpan().IndexOfAny([separator, '"', '\r', '\n']) >= 0;
        return needsQuotes ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
    }
}
