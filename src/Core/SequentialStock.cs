namespace Workshop.Core;

public static partial class PartCatalogue
{
    private static IEnumerable<StockPart> SequentialStock()
    {
        const string pins="""
        CD4017BE|Decade counter|Q5 Q1 Q0 Q2 Q6 Q7 Q3 VSS Q8 Q4 Q9 CO INH CLK MR VDD
        CD4022BE|Octal counter|Q1 Q0 Q2 Q5 Q6 NC Q3 VSS NC Q7 Q4 CO INH CLK MR VDD
        CD4024BE|7-bit counter|CLK MR Q7 Q6 Q5 Q4 VSS NC Q3 NC Q2 Q1 NC VDD
        CD4020BE|14-bit counter|Q12 Q13 Q14 Q6 Q5 Q7 Q4 VSS Q1 CLK MR Q9 Q8 Q10 Q11 VDD
        CD4040BE|12-bit counter|Q12 Q6 Q5 Q7 Q4 Q3 Q2 VSS Q1 CLK MR Q9 Q8 Q10 Q11 VDD
        CD4518BE|Dual BCD counter|1CK 1EN Q1A Q2A Q3A Q4A 1R VSS 2CK 2EN Q1B Q2B Q3B Q4B 2R VDD
        CD4520BE|Dual binary counter|1CK 1EN Q1A Q2A Q3A Q4A 1R VSS 2CK 2EN Q1B Q2B Q3B Q4B 2R VDD
        CD4013BE|Dual D flip-flop|Q1 /Q1 1CK 1R 1D 1S VSS 2S 2D 2R 2CK /Q2 Q2 VDD
        SN74HC74N|Dual D flip-flop|/1R 1D 1CK /1S Q1 /Q1 GND /Q2 Q2 /2S 2CK 2D /2R VCC
        SN74HC393N|Dual 4-bit counter|1CK 1MR Q1A Q1B Q1C Q1D GND Q2D Q2C Q2B Q2A 2MR 2CK VCC
        SN74HC595N|Latched shift register|QB QC QD QE QF QG QH GND QHs /CLR SCK RCK /OE SER QA VCC
        SN74HC164N|Serial to parallel|A B QA QB QC QD GND CLK /CLR QE QF QG QH VCC
        SN74HC165N|Parallel to serial|/LD CLK E F G H /QH GND QH SER A B C D INH VCC
        SN74HC161N|4-bit async clear|/MR CLK A B C D ENP GND /LD ENT QD QC QB QA TC VCC
        SN74HC163N|4-bit sync clear|/MR CLK A B C D ENP GND /LD ENT QD QC QB QA TC VCC
        SN74HC174N|Hex D flip-flop|/MR Q1 1D 2D Q2 3D Q3 GND CLK Q4 4D Q5 5D 6D Q6 VCC
        SN74HC175N|Quad D flip-flop|/MR Q1 /Q1 1D 2D /Q2 Q2 GND CLK Q3 /Q3 3D 4D /Q4 Q4 VCC
        SN74HC273N|Octal flip-flop|/MR Q1 1D 2D Q2 Q3 3D 4D Q4 GND CLK Q5 5D 6D Q6 Q7 7D 8D Q8 VCC
        SN74HC373N|Octal latch|/OE Q1 1D 2D Q2 Q3 3D 4D Q4 GND LE Q5 5D 6D Q6 Q7 7D 8D Q8 VCC
        SN74HC374N|Octal flip-flop|/OE Q1 1D 2D Q2 Q3 3D 4D Q4 GND CLK Q5 5D 6D Q6 Q7 7D 8D Q8 VCC
        SN74HC573N|Octal latch|/OE 1D 2D 3D 4D 5D 6D 7D 8D GND LE Q8 Q7 Q6 Q5 Q4 Q3 Q2 Q1 VCC
        SN74HC574N|Octal flip-flop|/OE 1D 2D 3D 4D 5D 6D 7D 8D GND CLK Q8 Q7 Q6 Q5 Q4 Q3 Q2 Q1 VCC
        SN74HC541N|Octal buffer|/G1 A1 A2 A3 A4 A5 A6 A7 A8 GND Q8 Q7 Q6 Q5 Q4 Q3 Q2 Q1 /G2 VCC
        """;
        foreach(var line in pins.Split('\n',StringSplitOptions.TrimEntries))
        {
            var row=line.Split('|');string id=row[0];
            bool cd=id.StartsWith("CD",StringComparison.Ordinal);
            yield return Inline("Chips",id,"Texas Instruments",row[1],"sequence",
                cd?"CMOS · 3–15 V model":"HC · 2–6 V model",
                "10 µs logic samples · tie unused inputs to rails",
                TiSheet+id[..^1].ToLowerInvariant()+".pdf",row[2],row[2].Split(' ').Length==20?25.4:19.3)
                with {MinVolts=cd?3:2,Volts=cd?15:6,OutputOhms=cd?250:25};
        }
    }
}
