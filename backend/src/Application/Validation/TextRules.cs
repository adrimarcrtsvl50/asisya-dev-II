namespace Asisya.Application.Validation;

/// <summary>
/// Reglas sobre el contenido de los textos que envía el cliente. Los caracteres de control no tienen sentido
/// en un nombre ni en una búsqueda, y la base rechaza U+0000 en cualquier texto: se descartan en la entrada
/// con un 400 en lugar de dejar que el error aparezca al guardar o al consultar.
/// </summary>
public static class TextRules
{
    /// <summary>Texto de una sola línea: sin caracteres de control ni mitades sueltas de un par sustituto.</summary>
    public static bool IsSingleLine(string? text) => IsClean(text, allowLineBreaks: false);

    /// <summary>Texto libre: además admite saltos de línea y tabuladores.</summary>
    public static bool IsFreeText(string? text) => IsClean(text, allowLineBreaks: true);

    private static bool IsClean(string? text, bool allowLineBreaks)
    {
        if (text is null)
        {
            return true;
        }

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (char.IsControl(character))
            {
                if (allowLineBreaks && character is '\n' or '\r' or '\t')
                {
                    continue;
                }

                return false;
            }

            if (!char.IsSurrogate(character))
            {
                continue;
            }

            // Un par sustituto solo es válido completo y en orden: alto seguido de bajo.
            var isPair = char.IsHighSurrogate(character)
                && index + 1 < text.Length
                && char.IsLowSurrogate(text[index + 1]);
            if (!isPair)
            {
                return false;
            }

            index++;
        }

        return true;
    }
}
