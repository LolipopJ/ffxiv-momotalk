using System.Text;
using Dalamud.Game.Text;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Plugin.Services;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace FFXIVMomoTalk.Chat;

internal delegate ReadOnlySeString FixedMacroEvaluator(ReadOnlySeStringSpan payload);

internal static class ChatTextExtractor
{
    public static string ExtractText(ReadOnlySeString seString, ISeStringEvaluator? evaluator = null)
    {
        if (seString.IsEmpty)
            return string.Empty;

        return ExtractText(seString.AsSpan(), evaluator is null ? null : span => evaluator.Evaluate(span));
    }

    internal static string ExtractText(ReadOnlySeStringSpan seString, FixedMacroEvaluator? evaluateFixed)
    {
        if (seString.IsEmpty)
            return string.Empty;

        var sb = new StringBuilder();
        AppendText(sb, seString, evaluateFixed, depth: 0, emitAutoTranslateIcons: true);
        return sb.ToString();
    }

    private static void AppendText(
        StringBuilder sb,
        ReadOnlySeStringSpan seString,
        FixedMacroEvaluator? evaluateFixed,
        int depth,
        bool emitAutoTranslateIcons
    )
    {
        foreach (var entry in seString.GetOffsetEnumerator())
        {
            var payload = entry.Payload;
            if (payload.Type == ReadOnlySePayloadType.Text)
            {
                sb.Append(Encoding.UTF8.GetString(payload.Body));
            }
            else if (payload.Type == ReadOnlySePayloadType.Macro)
            {
                switch (payload.MacroCode)
                {
                    case MacroCode.NewLine:
                        sb.Append('\n');
                        break;

                    case MacroCode.Hyphen:
                        sb.Append('-');
                        break;

                    case MacroCode.NonBreakingSpace:
                        sb.Append('\u00A0');
                        break;

                    case MacroCode.SoftHyphen:
                        break;

                    case MacroCode.Icon:
                    {
                        var exprEnum = payload.GetEnumerator();
                        if (exprEnum.MoveNext() && exprEnum.Current.TryGetUInt(out var iconId))
                        {
                            if (iconId == (uint)BitmapFontIcon.CrossWorld)
                                sb.Append((char)SeIconChar.CrossWorld);
                            else if (emitAutoTranslateIcons && iconId == (uint)BitmapFontIcon.AutoTranslateBegin)
                                sb.Append((char)SeIconChar.AutoTranslateOpen);
                            else if (emitAutoTranslateIcons && iconId == (uint)BitmapFontIcon.AutoTranslateEnd)
                                sb.Append((char)SeIconChar.AutoTranslateClose);
                        }

                        break;
                    }

                    case MacroCode.Fixed:
                    {
                        if (depth != 0 || evaluateFixed is null)
                            break;

                        var exprEnum = payload.GetEnumerator();
                        uint group = 0;
                        var hasGroup = exprEnum.MoveNext() && exprEnum.Current.TryGetUInt(out group);
                        var slice = new ReadOnlySeStringSpan(
                            seString.Data.Slice(entry.Offset, payload.EnvelopeByteLength)
                        );

                        ReadOnlySeString evaluated;
                        try
                        {
                            evaluated = evaluateFixed(slice);
                        }
                        catch
                        {
                            continue;
                        }

                        if (evaluated.IsEmpty)
                            break;

                        var inner = new StringBuilder();
                        AppendText(
                            inner,
                            evaluated.AsSpan(),
                            evaluateFixed: null,
                            depth: depth + 1,
                            emitAutoTranslateIcons: false
                        );
                        if (inner.Length > 0)
                        {
                            if (!hasGroup || group is not (100 or 200))
                            {
                                sb.Append((char)SeIconChar.AutoTranslateOpen);
                                sb.Append(inner);
                                sb.Append((char)SeIconChar.AutoTranslateClose);
                            }
                            else
                            {
                                sb.Append(inner);
                            }
                        }

                        break;
                    }
                }
            }
        }
    }
}
