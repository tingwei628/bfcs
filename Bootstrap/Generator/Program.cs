using System;
using System.Text;

internal sealed class BrainfuckGenerator
{
    // Each loop frame holds input, scratch cells, and two four-byte label IDs.
    // The offsets are relative to the active frame.
    private const int Input = 0, Compare = 1, Match = 2, Invalid = 3, Text = 4;
    private const int Counter = 5, Label = 9, LabelBytes = 4;
    private const int Push = 13, Pop = 14, Digit = 15, Nested = 16;
    private const int Copy = 17, ZeroValue = 18, ZeroFlag = 19, Frame = 20;

    private const string Header = """
    .assembly extern mscorlib {}
    .assembly BrainfuckProgram {}
    .module BrainfuckProgram.exe

    .class private auto ansi Program extends [mscorlib]System.Object {
      .field private static uint8[] tape

      .method private static uint8& Cell(int32 position) cil managed {
        .maxstack 3
        .locals init ([0] uint8[] grown, [1] int32 length)
        ldsfld uint8[] Program::tape
        ldlen
        conv.i4
        stloc.1
        ldarg.0
        ldloc.1
        blt CellReady
        ldloc.1
        ldc.i4.2
        mul
        ldarg.0
        ldc.i4.1
        add.ovf
        call int32 [mscorlib]System.Math::Max(int32, int32)
        newarr [mscorlib]System.Byte
        stloc.0
        ldsfld uint8[] Program::tape
        ldloc.0
        ldloc.1
        call void [mscorlib]System.Array::Copy(class [mscorlib]System.Array, class [mscorlib]System.Array, int32)
        ldloc.0
        stsfld uint8[] Program::tape
      CellReady:
        ldsfld uint8[] Program::tape
        ldarg.0
        ldelema [mscorlib]System.Byte
        ret
      }

      .method public static void Main() cil managed {
        .entrypoint
        .maxstack 3
        .locals init ([0] int32 position, [1] class [mscorlib]System.IO.Stream input,
                      [2] class [mscorlib]System.IO.Stream output)
        ldc.i4 3000
        newarr [mscorlib]System.Byte
        stsfld uint8[] Program::tape
        call class [mscorlib]System.IO.Stream [mscorlib]System.Console::OpenStandardInput()
        stloc.1
        call class [mscorlib]System.IO.Stream [mscorlib]System.Console::OpenStandardOutput()
        stloc.2
    """ + "\n";

    private const string Cell = """
        ldloc.0
        call uint8& Program::Cell(int32)
    """ + "\n";

    private const string Footer = """
        ldloc.2
        callvirt instance void [mscorlib]System.IO.Stream::Flush()
        ret
      }
    }
    """ + "\n";

    private const string BadBracket = """
        br UnmatchedClosingBracket
    """ + "\n";

    private static readonly (char Command, string Il)[] Rules =
    {
        ('+', Cell + "    dup\n    ldind.u1\n    ldc.i4.1\n    add\n    stind.i1\n"),
        ('-', Cell + "    dup\n    ldind.u1\n    ldc.i4.1\n    sub\n    stind.i1\n"),
        ('>', "    ldloc.0\n    ldc.i4.1\n    add.ovf\n    stloc.0\n"),
        ('<', "    ldloc.0\n    ldc.i4.1\n    sub.ovf\n    stloc.0\n"),
        ('.', "    ldloc.2\n" + Cell + "    ldind.u1\n"
            + "    callvirt instance void [mscorlib]System.IO.Stream::WriteByte(uint8)\n"),
        (',', Cell + "    ldloc.1\n"
            + "    callvirt instance int32 [mscorlib]System.IO.Stream::ReadByte()\n"
            + "    conv.u1\n    stind.i1\n")
    };

    private readonly StringBuilder code = new StringBuilder();
    private int position;

    private static void Main()
    {
        const int lineWidth = 100;
        string source = new BrainfuckGenerator().Generate().TrimEnd('\n');
        for (int offset = 0; offset < source.Length; offset += lineWidth)
        {
            Console.Write(source.Substring(offset, Math.Min(lineWidth, source.Length - offset)));
            Console.Write('\n');
        }
    }

    private void At(int cell)
    {
        int delta = cell - position;
        code.Append(delta >= 0 ? '>' : '<', Math.Abs(delta));
        position = cell;
    }

    private void Add(int cell, int delta)
    {
        At(cell);
        delta = ((delta + 128) & 255) - 128;
        code.Append(delta >= 0 ? '+' : '-', Math.Abs(delta));
    }

    private void Clear(int cell)
    {
        At(cell);
        code.Append("[-]");
    }

    private void Loop(int cell, Action body)
    {
        At(cell);
        code.Append('[');
        body();
        At(cell);
        code.Append(']');
    }

    private void Once(int cell, Action body)
    {
        Loop(cell, () =>
        {
            Clear(cell);
            body();
        });
    }

    private void MoveValue(int source, int target, int? secondTarget = null)
    {
        Loop(source, () =>
        {
            Add(source, -1);
            Add(target, 1);
            if (secondTarget is int cell) Add(cell, 1);
        });
    }

    private void CopyValue(int source, int target)
    {
        MoveValue(source, target, Copy);
        MoveValue(Copy, source);
    }

    private void IfZero(int cell, Action body)
    {
        CopyValue(cell, ZeroValue);
        Add(ZeroFlag, 1);
        Once(ZeroValue, () => Clear(ZeroFlag));
        Once(ZeroFlag, body);
    }

    private void PrintText(string text)
    {
        Clear(Text);
        int previous = 0;
        foreach (char value in text)
        {
            Add(Text, value - previous);
            code.Append('.');
            previous = value;
        }
    }

    private void PrintLabel(string kind)
    {
        // Unary groups separated by underscores encode a unique 32-bit ID.
        PrintText(kind);
        for (int index = 0; index < LabelBytes; index++)
        {
            CopyValue(Label + index, Digit);
            Loop(Digit, () =>
            {
                Add(Digit, -1);
                PrintText("x");
            });
            PrintText("_");
        }
    }

    private void IncrementId(int index = 0)
    {
        if (index == LabelBytes)
        {
            PrintText("    br LabelCounterOverflow\n");
            return;
        }

        int digit = Counter + index;
        Add(digit, 1);
        IfZero(digit, () => IncrementId(index + 1));
    }

    private void MatchCommand(char command, Action body)
    {
        CopyValue(Input, Compare);
        Add(Compare, -(command + 1));
        Add(Match, 1);
        Once(Compare, () => Clear(Match));
        Once(Match, body);
    }

    private void EndLoop()
    {
        Add(Invalid, 1);
        Once(Nested, () =>
        {
            Clear(Invalid);
            Add(Pop, 1);
        });
        Once(Invalid, () => PrintText(BadBracket));
    }

    private void PushFrame()
    {
        At(Push);
        code.Append("[-");
        IncrementId();
        MoveCounter(Frame);
        At(Frame);
        position = 0;
        Add(Nested, 1);
        for (int index = 0; index < LabelBytes; index++)
            CopyValue(Counter + index, Label + index);

        PrintText("    br ");
        PrintLabel("Check");
        PrintText("\n  ");
        PrintLabel("Body");
        PrintText(":\n");
        // The child frame's flag is zero, so this exits at the child.
        At(Push);
        code.Append(']');
    }

    private void PopFrame()
    {
        At(Pop);
        code.Append("[-");
        PrintText("  ");
        PrintLabel("Check");
        PrintText(":\n" + Cell + "    ldind.u1\n    brtrue ");
        PrintLabel("Body");
        PrintText("\n");
        for (int index = 0; index < LabelBytes; index++)
            Clear(Label + index);

        MoveCounter(-Frame);
        At(-Frame);
        position = 0;
        At(Pop);
        code.Append(']');
    }

    private void MoveCounter(int frameOffset)
    {
        for (int index = 0; index < LabelBytes; index++)
        {
            int digit = Counter + index;
            MoveValue(digit, digit + frameOffset);
        }
    }

    private string Generate()
    {
        PrintText(Header);
        At(Input);
        // Byte input returns 255 at EOF. Incrementing maps it to zero.
        code.Append(",+[");
        foreach (var (command, il) in Rules)
            MatchCommand(command, () => PrintText(il));

        MatchCommand('[', () => Add(Push, 1));
        MatchCommand(']', EndLoop);
        PushFrame();
        PopFrame();
        At(Input);
        code.Append(",+]");
        PrintText(Footer);
        return code.Append('\n').ToString();
    }
}
