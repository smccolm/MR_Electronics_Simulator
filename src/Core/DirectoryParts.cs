namespace Workshop.Core;

public static partial class PartCatalogue
{
    // Nominal package envelopes for layout studies. See docs/timers.md for
    // pin data provenance, compatibility checks and simulation boundaries.
    private static IEnumerable<StockPart> DirectoryParts()
    {
        foreach(string line in DirectoryRows.Split('\n',StringSplitOptions.TrimEntries))
        {
            string[] entry=line.Split('|');
            string id=entry[0],group=entry[1],label=entry[2],body=entry[3],pins=entry[4],link=entry[5];
            string source=link==""?"https://www.digikey.ca/en/products/result?keywords="+Uri.EscapeDataString(id):link;
            if(pins=="")
            {
                yield return new StockPart("References",id,"",label,"","reference",0,group,body,0,0,0,
                    "","","Reference only · no placement or simulation",source,[],Reviewed:"2026-12-28",
                    License:"Reference record. No model supplied.") {Volts=0,Amps=0,WireMm=0,LeadMm=0,MinSpan=0};
                continue;
            }
            int count=pins.Split(' ').Length;
            bool wide=body=="wide";
            double length=count switch
            {
                4=>4.6,6=>8.7,8=>9.81,14 or 16=>19.3,18=>22.86,20=>25.4,
                24=>31.75,28=>35.56,32=>41.28,40=>52.3,_=>throw new DomainError("PACKAGE_PINS",id)
            };
            yield return Inline("Layouts",id,"",label,"layout",group,
                "Pin layout only · no electrical model",source,pins,length,wide?13.97:6.35)
                with {Volts=0,Amps=0,Pitch=wide?"2.54 × 15.24 mm":"2.54 × 7.62 mm",
                    Package="DIP-"+count+(wide?" wide":""),
                    Pins=[..pins.Split(' ').Select((name,i)=>new StockPin(name,i<count/2?i:count-1-i,i<count/2?0:wide?-6:-3))],
                    License="Pin data adapted from KiCad Symbols 9.0.2 (CC BY-SA 4.0) and manual checks. See docs/timers.md."};
        }
    }

    private const string DirectoryRows="""
        NE555T|Timers & Oscillators|555 Timer|TO-99 Metal Can||https://www.one-electron.com/Archives/Semi/Signetics/Signetics%201973%20555%20556%20Timers.pdf
        SE555JG|Timers & Oscillators|555 Timer · see SE555P|8-CDIP Ceramic||
        SE555T|Timers & Oscillators|555 Timer|TO-99 Metal Can||https://www.one-electron.com/Archives/Semi/Signetics/Signetics%201973%20555%20556%20Timers.pdf
        NE558N|Timers & Oscillators|558 Quad Timer|16-DIP||
        CD4047BE|Timers & Oscillators|CMOS Low-Power Monostable/Astable Multivibrator|narrow|C R RC_COMMON /ASTABLE ASTABLE -TRIGGER VSS +TRIGGER EXT_RESET Q /Q RETRIGGER OSC_OUT VDD|https://www.ti.com/lit/ds/symlink/cd4047b.pdf
        CD4060BE|Timers & Oscillators|CMOS 14-Stage Ripple-Carry Binary Counter/Oscillator|narrow|Q12 Q13 Q14 Q6 Q5 Q7 Q4 VSS /Φ0 Φ0 /Φ1 CLR Q9 Q8 Q10 VDD|https://www.ti.com/lit/ds/symlink/cd4060b.pdf
        CD4541BE|Timers & Oscillators|CMOS Programmable Timer|narrow|RTC CTC RS NC AR MR VSS OUTPUT/Q Q//Q_SELECT MODE NC A B VDD|https://www.ti.com/lit/ds/symlink/cd4541b.pdf
        SN74LS121N|Timers & Oscillators|Monostable Multivibrator with Schmitt-Trigger Inputs|narrow|/Q NC A1 A2 B Q GND NC Rint Cext R/Cext NC NC VCC|https://www.ti.com/lit/ds/symlink/sn74ls121.pdf
        SN74LS123N|Timers & Oscillators|Dual Retriggerable Monostable Multivibrator|narrow|/1A 1B /1R /1Q 2Q 2C 2RC GND /2A 2B /2R /2Q 1Q 1C 1RC VCC|https://www.ti.com/lit/ds/symlink/sn74ls123.pdf
        SN74HC123N|Timers & Oscillators|High-Speed CMOS Dual Retriggerable Monostable Multivibrator|narrow|/1A 1B /1R /1Q 2Q 2C 2RC GND /2A 2B /2R /2Q 1Q 1C 1RC VCC|https://www.ti.com/lit/ds/symlink/sn74hc123.pdf
        XR2206CP|Timers & Oscillators|Monolithic Function Generator|16-PDIP||
        ICL8038CCPD|Timers & Oscillators|Precision Waveform Generator / Voltage-Controlled Oscillator|14-PDIP||
        CD4046BE|Timers & Oscillators|CMOS Micropower Phase-Locked Loop|narrow|PCP PC1 RefIn FOUT Inh C1 C2 VSS VCOin SFout R1 R2 PC2 SigIn ZOUT VDD|https://www.ti.com/lit/ds/symlink/cd4046b.pdf
        SN74HC4046AN|Timers & Oscillators|High-Speed CMOS Phase-Locked Loop with VCO|16-PDIP||
        NE567N|Timers & Oscillators|Tone Decoder / Phase-Locked Loop|narrow|OFLT_C LP_FLT_C INPUT VCC TIM_R TIM_RC GND OUTPUT|https://www.ti.com/lit/ds/symlink/lm567.pdf
        LM567CN|Timers & Oscillators|Tone Decoder / Phase-Locked Loop|narrow|OFLT_C LP_FLT_C INPUT VCC TIM_R TIM_RC GND OUTPUT|https://www.ti.com/product/LM567
        LM13700N|Operational Amplifiers|Dual Operational Transconductance Amplifier|narrow|1BIAS 1D 1+ 1- 1Y V- 1IN 1OUT 2OUT 2IN V+ 2Y 2- 2+ 2D 2BIAS|https://www.ti.com/product/LM13700
        INA128P|Operational Amplifiers|Precision Low-Power Instrumentation Amplifier|narrow|Rg - + V- Ref OUT V+ Rg|https://www.ti.com/product/INA128
        AD620ANZ|Operational Amplifiers|Low-Cost Low-Power Instrumentation Amplifier|narrow|Rg - + Vs- Ref OUT Vs+ Rg|https://www.analog.com/media/en/technical-documentation/data-sheets/AD620.pdf
        LM386N-1|Audio & Signal Processing|Low-Voltage Audio Power Amplifier|narrow|GAIN - + GND OUT V+ BYP GAIN|https://www.ti.com/product/LM386
        LM386N-4|Audio & Signal Processing|Low-Voltage High-Supply Audio Power Amplifier|narrow|GAIN - + GND OUT V+ BYP GAIN|https://www.ti.com/product/LM386
        TDA2030A|Audio & Signal Processing|18W Hi-Fi Audio Power Amplifier|Pentawatt-5||https://www.st.com/resource/en/datasheet/cd00000128.pdf
        TDA2050V|Audio & Signal Processing|32W Hi-Fi Audio Power Amplifier|Pentawatt-5||https://www.st.com/resource/en/datasheet/cd00000131.pdf
        LM3886T|Audio & Signal Processing|68W High-Performance Audio Power Amplifier|TO-220-11||https://www.ti.com/product/LM3886
        TDA7294V|Audio & Signal Processing|100V 100W DMOS Audio Amplifier with Mute/Standby|Multiwatt-15||https://www.st.com/resource/en/datasheet/tda7294.pdf
        PT2399|Audio & Signal Processing|CMOS Echo/Delay Audio Processor|narrow|VCC REF AGND DGND CLK_O VCO CC1 CC0 OP1-OUT OP1-IN OP2-IN OP2-OUT LPF2-IN LPF2-OUT LPF1-OUT LPF1-IN|https://www.princeton.com.tw/Portals/0/Product/PT2399_1.pdf
        LM3914N-1|Audio & Signal Processing|Linear Dot/Bar Display Driver|narrow|LED1 V- V+ RLO SIG RHI REFOUT REFADJ MODE LED10 LED9 LED8 LED7 LED6 LED5 LED4 LED3 LED2|https://www.ti.com/product/LM3914
        LM3915N-1|Audio & Signal Processing|Logarithmic 3dB/Step Dot/Bar Audio Level Display Driver|narrow|LED1 V- V+ RLO SIG RHI REFOUT REFADJ MODE LED10 LED9 LED8 LED7 LED6 LED5 LED4 LED3 LED2|https://www.ti.com/product/LM3915
        LM3916N-1|Audio & Signal Processing|VU Meter Dot/Bar Display Driver|narrow|LED1 V- V+ RLO SIG RHI REFOUT REFADJ MODE LED10 LED9 LED8 LED7 LED6 LED5 LED4 LED3 LED2|https://www.ti.com/product/LM3916
        SA612AN|Audio & Signal Processing|Double-Balanced Mixer and Oscillator for RF|narrow|IN1 IN2 GND OUT1 OUT2 OSC1 OSC2 VCC|
        NE602AN|Audio & Signal Processing|Double-Balanced Mixer and Oscillator for RF|narrow|IN1 IN2 GND OUT1 OUT2 OSC1 OSC2 VCC|
        MC1496P|Audio & Signal Processing|Balanced Modulator-Demodulator|14-PDIP||
        LM331N|Audio & Signal Processing|Precision Voltage-to-Frequency and Frequency-to-Voltage Converter|narrow|IOUT IREF FOUT GND RC THRESH COMPIN VS|https://www.ti.com/product/LM331
        LM2917N-8|Audio & Signal Processing|Frequency-to-Voltage Converter / Tachometer Driver|8-PDIP||https://www.ti.com/product/LM2917
        TL431CLP|Voltage Regulators & Power Management|Programmable Precision Shunt Voltage Reference|TO-92||https://www.ti.com/product/TL431
        LM336Z-2.5|Voltage Regulators & Power Management|2.5V Integrated Reference Diode|TO-92||
        LM336Z-5.0|Voltage Regulators & Power Management|5.0V Integrated Reference Diode|TO-92||
        LM723CN|Voltage Regulators & Power Management|Precision Adjustable Voltage Regulator Controller|narrow|NC CL CS IN- IN+ REF V- NC VZ OUT VC V+ COMP NC|https://www.ti.com/product/LM723
        ICL7660CPA|Voltage Regulators & Power Management|Switched-Capacitor CMOS Voltage Inverter/Doubler|narrow|NC CAP+ GND CAP- VOUT LV OSC V+|
        MAX1044CPA|Voltage Regulators & Power Management|Switched-Capacitor Voltage Converter|narrow|BOOST CAP+ GND CAP- OUT LV OSC V+|
        TC7662BCPA|Voltage Regulators & Power Management|Charge Pump DC-to-DC Voltage Converter|8-PDIP||
        MC34063AP1|Voltage Regulators & Power Management|Step-Up/Down/Inverting Switching Regulator Controller|narrow|SwC SwE TC GND Vfb Vin Ipk DC|https://www.onsemi.com/pub_link/Collateral/MC34063A-D.PDF
        LM2576T-5.0|Voltage Regulators & Power Management|5V 3A Simple Switcher Step-Down Buck Regulator|TO-220-5||https://www.ti.com/product/LM2576
        LM2576T-ADJ|Voltage Regulators & Power Management|Adjustable 3A Simple Switcher Step-Down Buck Regulator|TO-220-5||https://www.ti.com/product/LM2576
        LM2577T-ADJ|Voltage Regulators & Power Management|Adjustable 3A Simple Switcher Step-Up Boost Regulator|TO-220-5||https://www.ti.com/product/LM2577
        TL494CN|Voltage Regulators & Power Management|Switchmode Pulse-Width-Modulation|narrow|1IN+ 1IN- FB DTC CT RT GND C1 E1 E2 C2 VCC OUTCTRL REF 2IN- 2IN+|https://www.ti.com/lit/ds/symlink/tl494.pdf
        SG3525AN|Voltage Regulators & Power Management|Regulating Pulse-Width Modulator Controller|narrow|INV NI SYNC OSC CT RT DISCH SS COMP SD OUTA GND VC OUTB VIN REF|
        UC3842AN|Voltage Regulators & Power Management|Current-Mode PWM Controller for Off-Line/DC-DC Converters|narrow|COMP VFB CS RT/CT GND OUT VCC REF|https://www.ti.com/product/UC3842
        IR2110PBF|Voltage Regulators & Power Management|High and Low Side Half-Bridge MOSFET/IGBT Driver|narrow|LO COM VCC NC VS VB HO NC VDD HIN SD LIN VSS NC|
        TC4427EPA|Voltage Regulators & Power Management|Dual 1.5A High-Speed Non-Inverting Power MOSFET Driver|narrow|NC INA GND INB OUTB VDD OUTA NC|
        MCP73831T-2ACI/OT|Voltage Regulators & Power Management|Li-ion charger · SOT-23-5|SOT-23-5||https://www.microchip.com/en-us/product/MCP73831
        BQ2002PN|Voltage Regulators & Power Management|Fast-Charge NiCd/NiMH Battery Management IC|8-PDIP||https://www.ti.com/product/BQ2002
        UDN2981A|Motor, Relay & Load Drivers|8-Channel High-Voltage High-Current Source Driver|narrow|I1 I2 I3 I4 I5 I6 I7 I8 VS GND O8 O7 O6 O5 O4 O3 O2 O1|
        L293D|Motor, Relay & Load Drivers|Quadruple Half-H Driver with Internal Clamp Diodes|narrow|EN1,2 1A 1Y GND GND 2Y 2A VCC2 EN3,4 3A 3Y GND GND 4Y 4A VCC1|https://www.ti.com/lit/ds/symlink/l293.pdf
        SN754410NE|Motor, Relay & Load Drivers|Quadruple Half-H Driver|narrow|1,2EN 1A 1Y GND GND 2Y 2A VCC2 3,4EN 3A 3Y GND GND 4Y 4A VCC1|https://www.ti.com/lit/ds/symlink/sn754410.pdf
        L298N|Motor, Relay & Load Drivers|Dual Full-Bridge Motor Driver|Multiwatt-15||https://www.st.com/st-web-ui/static/active/en/resource/technical/document/datasheet/CD00000240.pdf
        L297|Motor, Relay & Load Drivers|Stepper Motor Controller IC|narrow|SYNC GND HOME A INH1 B C INH2 D ENABLE CONTROL Vs SENS2 SENS1 Vref OSC CW CLOCK HALF RESET|
        DRV8825|Motor, Relay & Load Drivers|Stepper motor driver · HTSSOP-28|HTSSOP-28||https://www.ti.com/product/DRV8825
        MAX7219CNG|Motor, Relay & Load Drivers|Serially Interfaced 8-Digit LED Display Driver|narrow|DIN DIG_0 DIG_4 GND DIG_6 DIG_2 DIG_3 DIG_7 GND DIG_5 DIG_1 LOAD CLK SEG_A SEG_F SEG_B SEG_G ISET V+ SEG_C SEG_E SEG_DP SEG_D DOUT|
        TLC5940NT|Motor, Relay & Load Drivers|16-Channel LED Driver with Dot Correction and Grayscale PWM|narrow|OUT1 OUT2 OUT3 OUT4 OUT5 OUT6 OUT7 OUT8 OUT9 OUT10 OUT11 OUT12 OUT13 OUT14 OUT15 XERR SOUT GSCLK DCPRG IREF VCC GND BLANK XLAT SCLK SIN VPRG OUT0|https://www.ti.com/lit/ds/symlink/tlc5940.pdf
        ICM7218AIPI|Motor, Relay & Load Drivers|8-Digit LED Display Decoder/Driver|28-PDIP||
        6N137|Optocouplers & Isolation|High-Speed 10MBd Logic Gate Optocoupler|narrow|NC A C NC GND VO EN VCC|https://docs.broadcom.com/docs/AV02-0940EN
        6N138|Optocouplers & Isolation|Low-Input Current High-Gain Split-Darlington Optocoupler for MIDI|narrow|NC A K NC GND VO VB VCC|https://www.onsemi.com/pub/Collateral/HCPL2731-D.pdf
        H11L1M|Optocouplers & Isolation|High-Speed Schmitt Trigger Output Optocoupler|narrow|A K NC GND OUT VCC|https://www.onsemi.com/pub/Collateral/H11L3M-D.PDF
        MOC3021M|Optocouplers & Isolation|Random-Phase Triac Driver Optocoupler|narrow|A K NC MT1 NC MT2|https://www.onsemi.com/pub/Collateral/MOC3023M-D.PDF
        MOC3041M|Optocouplers & Isolation|Zero-Cross Triac Driver Optocoupler|narrow|A K NC MT1 NC MT2|https://www.onsemi.com/pub/Collateral/MOC3043M-D.pdf
        TLP250|Optocouplers & Isolation|IGBT/Power MOSFET Gate Drive Optocoupler|narrow|NC A C NC VEE VO VO VCC|
        LTV-847|Optocouplers & Isolation|Quad-Channel Phototransistor Optocoupler|narrow|1A 1K 2A 2K 3A 3K 4A 4K 4E 4C 3E 3C 2E 2C 1E 1C|
        SN74HC30N|7400-Series Logic (HC/HCT/LS)|8-Input Positive-NAND Gate · see CD74HC30E|14-PDIP||
        SN74LS47N|7400-Series Logic (HC/HCT/LS)|BCD-to-7-Segment Decoder/Driver with Open-Collector Outputs|narrow|B C LT BI RBI D A GND e d c b a g f VCC|https://www.ti.com/lit/ds/symlink/sn74ls47.pdf
        SN74LS48N|7400-Series Logic (HC/HCT/LS)|BCD-to-7-Segment Decoder/Driver with Internal Pull-Ups|narrow|B C LT BI RBI D A GND e d c b a g f VCC|https://www.ti.com/lit/ds/symlink/sn74ls48.pdf
        SN74LS76AN|7400-Series Logic (HC/HCT/LS)|Dual J-K Flip-Flop with Preset and Clear|narrow|1CK /1S /1R 1J VCC 2CK /2S /2R 2J /2Q 2Q 2K GND /1Q 1Q 1K|https://www.ti.com/lit/ds/symlink/sn74ls76a.pdf
        SN74HC85N|7400-Series Logic (HC/HCT/LS)|4-Bit Magnitude Comparator · see CD74HC85E|16-PDIP||
        SN74LS90N|7400-Series Logic (HC/HCT/LS)|Decade and Binary Counter|narrow|CP1..3 R0(1) R0(2) NC VCC R9(1) R9(2) Q2 Q1 GND Q3 Q0 NC CP0|https://www.ti.com/lit/ds/symlink/sn74ls90.pdf
        SN74LS93N|7400-Series Logic (HC/HCT/LS)|4-Bit Binary Ripple Counter|narrow|CP1..3 R0(1) R0(2) NC VCC NC NC Q2 Q1 GND Q3 Q0 NC CP0|https://www.ti.com/lit/ds/symlink/sn74ls93.pdf
        SN74HC154N|7400-Series Logic (HC/HCT/LS)|4-Line to 16-Line Decoder/Demultiplexer|24-PDIP||https://www.ti.com/lit/gpn/sn74LS154
        SN74LS181N|7400-Series Logic (HC/HCT/LS)|4-Bit Arithmetic Logic Unit|wide|B0 A0 S3 S2 S1 S0 Cn M F0 F1 F2 GND F3 A=B X Cn+4 Y B3 A3 B2 A2 B1 A1 VCC|https://www.ti.com/lit/ds/symlink/sn74ls181.pdf
        SN74HC193N|7400-Series Logic (HC/HCT/LS)|Synchronous 4-Bit Up/Down Binary Counter with Dual Clock|narrow|B QB QA DOWN UP QC QD GND D C /LOAD /CO /BO CLR A VCC|https://www.ti.com/lit/ds/symlink/sn74hc193.pdf
        SN74HC194N|7400-Series Logic (HC/HCT/LS)|4-Bit Bidirectional Universal Shift Register|narrow|/R Rser P0 P1 P2 P3 Lser GND SO S1 CK Q3 Q2 Q1 Q0 VDD|https://www.ti.com/lit/ds/symlink/sn74hc194.pdf
        SN74HC259N|7400-Series Logic (HC/HCT/LS)|8-Bit Addressable Latch|narrow|A0 A1 A2 Q0 Q1 Q2 Q3 GND Q4 Q5 Q6 Q7 D E Clr VCC|https://www.ti.com/lit/ds/symlink/sn74hc259.pdf
        SN74HC283N|7400-Series Logic (HC/HCT/LS)|4-Bit Binary Full Adder with Fast Carry · see CD74HC283E|16-PDIP||
        SN74HC390N|7400-Series Logic (HC/HCT/LS)|Dual 4-Bit Decade Counter|narrow|/CK0 CLR Q0 /Ck1 Q1 Q2 Q3 GND Q3 Q2 Q1 /Ck1 Q0 CLR /CK0 VCC|https://www.ti.com/lit/ds/symlink/sn74hc390.pdf
        CD4007UBE|4000-Series CMOS Logic|CMOS Dual Complementary Pair Plus Inverter|14-PDIP||https://www.ti.com/lit/ds/symlink/cd4007ub.pdf
        CD4015BE|4000-Series CMOS Logic|CMOS Dual 4-Stage Static Shift Register|narrow|CP Q4 Q3 Q2 Q1 MR D Vss CP Q4 Q3 Q2 Q1 MR D Vdd|https://www.ti.com/lit/ds/symlink/cd4015b.pdf
        CD4016BE|4000-Series CMOS Logic|CMOS Quad Bilateral Analog/Digital Switch|narrow|1A 1B 2B 2A 2EN 3EN VSS 3A 3B 4B 4A 4EN 1EN VDD|https://www.ti.com/lit/ds/symlink/cd4016b.pdf
        CD4021BE|4000-Series CMOS Logic|CMOS 8-Stage Static Shift Register|narrow|P7 Q5 Q7 P3 P2 P1 P0 Vss PL CP DS Q6 P4 P5 P6 Vdd|https://www.ti.com/lit/ds/symlink/cd4021b.pdf
        CD4026BE|4000-Series CMOS Logic|CMOS Decade Counter/Divider with Decoded 7-Segment Display Outputs|narrow|CLK INH DEI DEO CO F G VSS D A E B C /C MR VDD|https://www.ti.com/lit/ds/symlink/cd4026b.pdf
        CD4027BE|4000-Series CMOS Logic|CMOS Dual J-K Master-Slave Flip-Flop|narrow|Q /Q CK R K J S VSS S J K R CK /Q Q VDD|https://www.ti.com/lit/ds/symlink/cd4027b.pdf
        CD4029BE|4000-Series CMOS Logic|CMOS Presettable Up/Down Counter, Binary or BCD-Decade|narrow|PL Q3 P3 P0 /CE Q0 /TC VSS B/D U/D Q1 P1 P2 Q2 CK VDD|https://www.ti.com/lit/ds/symlink/cd4029b.pdf
        CD4042BE|4000-Series CMOS Logic|CMOS Quad Clocked D Latch|16-PDIP||https://www.ti.com/lit/ds/symlink/cd4042b.pdf
        CD4043BE|4000-Series CMOS Logic|CMOS Quad 3-State R/S Latch|16-PDIP||https://www.ti.com/lit/ds/symlink/cd4043b.pdf
        CD4044BE|4000-Series CMOS Logic|CMOS Quad 3-State R/S Latch|16-PDIP||https://www.ti.com/lit/ds/symlink/cd4044b.pdf
        CD4051BE|4000-Series CMOS Logic|CMOS Single 8-Channel Analog Multiplexer/Demultiplexer|narrow|X4 X6 X X7 X5 /E VEE Vss C B A X3 X0 X1 X2 Vdd|https://www.ti.com/lit/ds/symlink/cd4051b.pdf
        CD4052BE|4000-Series CMOS Logic|CMOS Differential 4-Channel Analog Multiplexer/Demultiplexer|narrow|Y0 Y2 Y Y3 Y1 /E VEE Vss A1 A0 X3 X0 X X1 X2 Vdd|https://www.ti.com/lit/ds/symlink/cd4052b.pdf
        CD4053BE|4000-Series CMOS Logic|CMOS Triple 2-Channel Analog Multiplexer/Demultiplexer|narrow|Y1 Y0 Z1 Z Z0 INH VEE VSS C B A X0 X1 X Y VDD|https://www.ti.com/lit/ds/symlink/cd4053b.pdf
        CD4066BE|4000-Series CMOS Logic|CMOS Quad Bilateral Analog Switch|narrow|1A 1B 2B 2A 2EN 3EN VSS 3A 3B 4B 4A 4EN 1EN VDD|https://www.ti.com/lit/ds/symlink/cd4066b.pdf
        CD4067BE|4000-Series CMOS Logic|CMOS 16-Channel Analog Multiplexer/Demultiplexer|wide|COM X7 X6 X5 X4 X3 X2 X1 X0 A B VSS D C INH X15 X14 X13 X12 X11 X10 X9 X8 VDD|https://www.ti.com/lit/ds/symlink/cd4067b.pdf
        CD4094BE|4000-Series CMOS Logic|CMOS 8-Stage Shift-and-Store Bus Register|narrow|STR D CP QP0 QP1 QP2 QP3 VSS QS1 QS2 QP7 QP6 QP5 QP4 OE VDD|https://www.ti.com/lit/ds/symlink/cd4094b.pdf
        CD4511BE|4000-Series CMOS Logic|CMOS BCD-to-7-Segment Latch/Decoder/Driver|narrow|DB DC /LT /BI /EL DD DA Vss Qe Qd Qc Qb Qa Qg Qf Vdd|https://www.ti.com/lit/ds/symlink/cd4511b.pdf
        CD4514BE|4000-Series CMOS Logic|CMOS 4-Bit Latched 4-to-16 Line Decoder|wide|EL A0 A1 Q7 Q6 Q5 Q4 Q3 Q1 Q2 Q0 Vss Q13 Q12 Q15 Q14 Q9 Q8 Q11 Q10 A2 A3 /EN Vdd|https://www.ti.com/lit/ds/symlink/cd4514b.pdf
        CD4538BE|4000-Series CMOS Logic|CMOS Dual Precision Retriggerable/Resettable Monostable Multivibrator|narrow|1C 1RC /1R 1A 1B 1Q /1Q VSS /2Q 2Q 2B 2A /2R 2RC 2C VDD|https://www.ti.com/lit/ds/symlink/cd4538b.pdf
        CD4543BE|4000-Series CMOS Logic|CMOS BCD-to-7-Segment Latch/Decoder/Driver for LCDs|narrow|LD DC DB DD DA PH BI Vss Qa Qb Qc Qd Qe Qg Qf Vdd|https://www.ti.com/lit/ds/symlink/cd4543b.pdf
        CD4584BE|4000-Series CMOS Logic|CMOS Hex Schmitt Trigger|narrow|1A 1Y 2A 2Y 3A 3Y VSS 4Y 4A 5Y 5A 6Y 6A VDD|https://www.ti.com/lit/ds/symlink/cd4584b.pdf
        MCP23017-E/SP|Interface, Transceivers & I/O Expanders|16-Bit I2C I/O Expander with Serial Interface|narrow|GPB0 GPB1 GPB2 GPB3 GPB4 GPB5 GPB6 GPB7 VDD VSS NC SCK SDA NC A0 A1 A2 /RESET INTB INTA GPA0 GPA1 GPA2 GPA3 GPA4 GPA5 GPA6 GPA7|https://www.microchip.com/en-us/product/MCP23017
        MCP23S17-E/SP|Interface, Transceivers & I/O Expanders|16-Bit SPI I/O Expander with Serial Interface|narrow|GPB0 GPB1 GPB2 GPB3 GPB4 GPB5 GPB6 GPB7 VDD VSS /CS SCK SI SO A0 A1 A2 /RESET INTB INTA GPA0 GPA1 GPA2 GPA3 GPA4 GPA5 GPA6 GPA7|https://www.microchip.com/en-us/product/MCP23S17
        MCP23008-E/P|Interface, Transceivers & I/O Expanders|8-Bit I2C I/O Expander with Serial Interface|narrow|SCL SDA A2 A1 A0 /RESET NC INT VSS GP0 GP1 GP2 GP3 GP4 GP5 GP6 GP7 VDD|https://www.microchip.com/en-us/product/MCP23008
        PCF8574P|Interface, Transceivers & I/O Expanders|Remote 8-Bit I/O Expander for I2C-Bus with Interrupt|narrow|A0 A1 A2 P0 P1 P2 P3 GND P4 P5 P6 P7 /INT SCL SDA VDD|https://www.nxp.com/docs/en/data-sheet/PCF8574_PCF8574A.pdf
        MAX232CPE|Interface, Transceivers & I/O Expanders|Dual EIA-232 Driver/Receiver with Charge Pump|narrow|C1+ VS+ C1- C2+ C2- VS- T2OUT R2IN R2OUT T2IN T1IN R1OUT R1IN T1OUT GND VCC|https://www.ti.com/lit/ds/symlink/max232.pdf
        MAX485CPA|Interface, Transceivers & I/O Expanders|Low-Power Slew-Rate-Limited RS-485/RS-422 Transceiver|narrow|RO /RE DE DI GND A B VCC|
        SN75176BP|Interface, Transceivers & I/O Expanders|Differential Bus Transceiver for RS-485/RS-422|narrow|R /RE DE D GND A B VCC|https://www.ti.com/lit/ds/symlink/sn75176a.pdf
        MCP2551-I/P|Interface, Transceivers & I/O Expanders|High-Speed CAN Bus Transceiver|narrow|TXD VSS VDD RXD Vref CANL CANH Rs|https://www.microchip.com/en-us/product/MCP2551
        MCP2515-I/P|Interface, Transceivers & I/O Expanders|Stand-Alone CAN Controller with SPI Interface|narrow|TXCAN RXCAN CLKOUT/SOF /TX0RTS /TX1RTS /TX2RTS OSC2 OSC1 VSS /RX1BF /RX0BF /INT SCK SI SO /CS /RESET VDD|https://www.microchip.com/en-us/product/MCP2515
        FT232RL|Interface, Transceivers & I/O Expanders|USB UART · SSOP-28|SSOP-28||https://ftdichip.com/products/ft232rl/
        MCP2200-I/P|Interface, Transceivers & I/O Expanders|USB 2.0 to UART Protocol Converter with GPIO|20-PDIP||https://www.microchip.com/en-us/product/MCP2200
        TXB0108|Interface, Transceivers & I/O Expanders|8-bit level translator · surface mount|surface mount||https://www.ti.com/product/TXB0108
        CD40109BE|Interface, Transceivers & I/O Expanders|CMOS Quad Low-to-High Voltage Level Shifter|narrow|VCC ENABLE_A A E F B ENABLE_B VSS ENABLE_C C G NC H D ENABLE_D VDD|https://www.ti.com/lit/ds/symlink/cd40109b.pdf
        74LVC245AN|Interface, Transceivers & I/O Expanders|Octal Bus Transceiver with 5V-Tolerant Inputs for 3.3V-to-5V Level Shifting|20-DIP||
        MAX6816EUS|Interface, Transceivers & I/O Expanders|Switch debouncer · SOT-143|SOT-143||https://www.analog.com/en/products/max6816.html
        MC14490P|Interface, Transceivers & I/O Expanders|Hex Contact Bounce Eliminator|16-PDIP||
        MCP3008-I/P|Data Converters (ADC & DAC)|8-Channel 10-Bit Analog-to-Digital Converter with SPI Interface|narrow|CH0 CH1 CH2 CH3 CH4 CH5 CH6 CH7 DGND /CS/SHDN Din Dout CLK AGND Vref Vdd|https://www.microchip.com/en-us/product/MCP3008
        MCP3004-I/P|Data Converters (ADC & DAC)|4-Channel 10-Bit Analog-to-Digital Converter with SPI Interface|narrow|CH0 CH1 CH2 CH3 NC NC DGND /CS/SHDN Din Dout CLK AGND Vref Vdd|https://www.microchip.com/en-us/product/MCP3004
        MCP3208-CI/P|Data Converters (ADC & DAC)|8-Channel 12-Bit Analog-to-Digital Converter with SPI Interface|narrow|CH0 CH1 CH2 CH3 CH4 CH5 CH6 CH7 DGND /CS/SHDN Din Dout CLK AGND Vref Vdd|https://www.microchip.com/en-us/product/MCP3208
        ADC0804LCN|Data Converters (ADC & DAC)|8-Bit Parallel Microprocessor-Compatible ADC|narrow|/CS /RD /WR CLKIN /INT VIN+ VIN- AGND REF/2 DGND D7 D6 D5 D4 D3 D2 D1 D0 CLKR VCC|https://www.ti.com/product/ADC0804
        ADC0808CCN|Data Converters (ADC & DAC)|8-Bit Parallel ADC with 8-Channel Multiplexer|28-PDIP||https://www.ti.com/product/ADC0808
        PCF8591P|Data Converters (ADC & DAC)|8-Bit 4-Channel ADC and Single-Channel DAC with I2C Interface|narrow|AIN0 AIN1 AIN2 AIN3 A0 A1 A2 VSS SDA SCL OSC EXT AGND VREF AOUT VDD|https://www.nxp.com/docs/en/data-sheet/PCF8591.pdf
        MCP4921-E/P|Data Converters (ADC & DAC)|12-Bit Single Voltage-Output DAC with SPI Interface|narrow|VDD /CS SCK SDI /LDAC VrefA AVSS VoutA|https://www.microchip.com/en-us/product/MCP4921
        MCP4922-E/P|Data Converters (ADC & DAC)|12-Bit Dual Voltage-Output DAC with SPI Interface|narrow|VDD NC /CS SCK SDI NC NC /LDAC /SHDN VoutB VrefB AVSS VrefA VoutA|https://www.microchip.com/en-us/product/MCP4922
        MCP4822-E/P|Data Converters (ADC & DAC)|12-Bit Dual Voltage-Output DAC with Internal Vref and SPI|narrow|Vdd /CS SCK SDI /LDAC VB Vss VA|https://www.microchip.com/en-us/product/MCP4822
        DAC0808LCN|Data Converters (ADC & DAC)|8-Bit Parallel Multiplying Digital-to-Analog Converter|narrow|NC GND VEE OUT MSB A2 A3 A4 A5 A6 A7 LSB VCC REF+ REF- COMP|https://www.ti.com/product/DAC0808
        MCP4131-103E/P|Data Converters (ADC & DAC)|10k Ohm Single 7-Bit Digital Potentiometer with SPI|narrow|/CS SCK SDIO VSS A W B VDD|https://www.microchip.com/en-us/product/MCP4131
        MCP4251-103E/P|Data Converters (ADC & DAC)|10k Ohm Dual 8-Bit Digital Potentiometer with SPI|narrow|/CS SCK SDI VSS 1B 1W 1A 0A 0W 0B /WP /SHDN SDO VDD|https://www.microchip.com/en-us/product/MCP4251
        X9C103P|Data Converters (ADC & DAC)|10k Ohm Non-Volatile Digital Potentiometer|narrow|/INC U/D VH VSS VW VL /CS VCC|
        24LC256-I/P|Memory & Real-Time Clocks|256 Kbit|narrow|A0 A1 A2 GND SDA SCL WP VCC|https://ww1.microchip.com/downloads/en/devicedoc/21203m.pdf
        24LC512-I/P|Memory & Real-Time Clocks|512 Kbit|narrow|A0 A1 A2 GND SDA SCL WP VCC|https://ww1.microchip.com/downloads/en/DeviceDoc/21754M.pdf
        AT24C256-10PU-2.7|Memory & Real-Time Clocks|256 Kbit Two-Wire Serial EEPROM|narrow|A0 A1 A2 GND SDA SCL WP VCC|https://ww1.microchip.com/downloads/en/devicedoc/21203m.pdf
        25LC256-I/P|Memory & Real-Time Clocks|256 Kbit SPI Bus Serial EEPROM|narrow|/CS MISO /WP GND MOSI SCK /HOLD VCC|https://ww1.microchip.com/downloads/en/DeviceDoc/21832H.pdf
        23LC1024-I/P|Memory & Real-Time Clocks|1 Mbit|narrow|/CS SO SIO2 VSS SI SCK /HOLD VCC|https://www.microchip.com/en-us/product/23LC1024
        AT28C256-15PU|Memory & Real-Time Clocks|256 Kbit|wide|A14 A12 A7 A6 A5 A4 A3 A2 A1 A0 I0 I1 I2 GND I3 I4 I5 I6 I7 /CE A10 /OE A11 A9 A8 A13 /WE VCC|
        AS6C62256-55PCN|Memory & Real-Time Clocks|256 Kbit|wide|A14 A12 A7 A6 A5 A4 A3 A2 A1 A0 D0 D1 D2 VSS D3 D4 D5 D6 D7 /CE A10 /OE A11 A9 A8 A13 /WE VCC|
        AS6C4008-55PCN|Memory & Real-Time Clocks|4 Mbit|wide|A18 A16 A14 A12 A7 A6 A5 A4 A3 A2 A1 A0 DQ0 DQ1 DQ2 VSS DQ3 DQ4 DQ5 DQ6 DQ7 CE# A10 OE# A11 A9 A8 A13 WE# A17 A15 VCC|https://www.alliancememory.com/wp-content/uploads/pdf/AS6C4008.pdf
        SST39SF040-70-4C-PHE|Memory & Real-Time Clocks|4 Mbit|wide|A18 A16 A15 A12 A7 A6 A5 A4 A3 A2 A1 A0 D0 D1 D2 GND D3 D4 D5 D6 D7 CE A10 OE A11 A9 A8 A13 A14 A17 PGM VCC|https://ww1.microchip.com/downloads/en/DeviceDoc/25022B.pdf
        DS1307+|Memory & Real-Time Clocks|64 x 8 Serial I2C Real-Time Clock with NV RAM|narrow|X1 X2 VBAT GND SDA SCL SQW/OUT VCC|
        DS1302+|Memory & Real-Time Clocks|Trickle-Charge 3-Wire Serial Timekeeping Chip|narrow|VCC2 X1 X2 GND CE I/O SCLK VCC1|
        PCF8563P|Memory & Real-Time Clocks|Low-Power I2C Real-Time Clock/Calendar|narrow|OSCI OSCO /INT VSS SDA SCL CLKOUT VDD|
        ATMEGA328P-PU|Microcontrollers & Microprocessors|8-Bit AVR Microcontroller|narrow|/RESET/PC6 PD0 PD1 PD2 PD3 PD4 VCC GND XTAL1/PB6 XTAL2/PB7 PD5 PD6 PD7 PB0 PB1 PB2 PB3 PB4 PB5 AVCC AREF GND PC0 PC1 PC2 PC3 PC4 PC5|https://www.microchip.com/en-us/product/ATmega328P
        ATMEGA1284P-PU|Microcontrollers & Microprocessors|8-Bit AVR Microcontroller|wide|PB0 PB1 PB2 PB3 PB4 PB5 PB6 PB7 /RESET VCC GND XTAL2 XTAL1 PD0 PD1 PD2 PD3 PD4 PD5 PD6 PD7 PC0 PC1 PC2 PC3 PC4 PC5 PC6 PC7 AVCC GND AREF PA7 PA6 PA5 PA4 PA3 PA2 PA1 PA0|https://www.microchip.com/en-us/product/ATmega1284P
        ATTINY85-20PU|Microcontrollers & Microprocessors|8-Bit AVR Microcontroller|narrow|/RESET/PB5 XTAL1/PB3 XTAL2/PB4 GND AREF/PB0 PB1 PB2 VCC|https://www.microchip.com/en-us/product/ATtiny85
        ATTINY84A-PU|Microcontrollers & Microprocessors|8-Bit AVR Microcontroller|narrow|VCC XTAL1/PB0 XTAL2/PB1 /RESET/PB3 PB2 PA7 PA6 PA5 PA4 PA3 PA2 PA1 AREF/PA0 GND|https://www.microchip.com/en-us/product/ATtiny84A
        ATTINY2313A-PU|Microcontrollers & Microprocessors|8-Bit AVR Microcontroller|narrow|PA2//RESET PD0 PD1 PA1/XTAL2 PA0/XTAL1 PD2 PD3 PD4 PD5 GND PD6 PB0 PB1 PB2 PB3 PB4 PB5 PB6 PB7 VCC|https://www.microchip.com/en-us/product/ATtiny2313A
        PIC16F877A-I/P|Microcontrollers & Microprocessors|8-Bit PIC Microcontroller|wide|/MCLR/Vpp AN0/RA0 AN1/RA1 CVref/Vref-/AN2/RA2 Vref+/AN3/RA3 C1OUT/T0CKI/RA4 /SS/C2OUT/AN4/RA5 RE0//RD/AN5 RE1//WR/AN6 RE2//CS/AN7 VDD VSS OSC1/CLKI OSC2/CLKO T1OSO/T1CKI/RC0 T1OSI/CCP2/RC1 CCP1/RC2 SCK/SCL/RC3 RD0/PSP0 RD1/PSP1 RD2/PSP2 RD3/PSP3 SDI/SDA/RC4 SDO/RC5 CK/TX/RC6 DT/RX/RC7 RD4/PSP4 RD5/PSP5 RD6/PSP6 RD7/PSP7 VSS VDD INT/RB0 RB1 RB2 PGM/RB3 RB4 RB5 PGC/RB6 PGD/RB7|https://www.microchip.com/en-us/product/PIC16F877A
        PIC16F628A-I/P|Microcontrollers & Microprocessors|8-Bit PIC Microcontroller|narrow|Vref/AN2/RA2 CMP1/AN3/RA3 TOCKI/CMP2/RA4 /MCLR/Vpp/RA5 VSS RB0/INT RB1/RX/DT RB2/TX/CK RB3/CCP1 RB4/PGM RB5 RB6/T1OSC0/T1CKI/PGC RB7/T1OSI/PGD VDD CLKOUT/OSC2/RA6 CLKIN/OSC1/RA7 AN0/RA0 AN1/RA1|https://www.microchip.com/en-us/product/PIC16F628A
        PIC12F675-I/P|Microcontrollers & Microprocessors|8-Bit PIC Microcontroller with 10-Bit ADC|narrow|VDD GP5 GP4 GP3 GP2 GP1 GP0 VSS|https://www.microchip.com/en-us/product/PIC12F675
        PIC18F4550-I/P|Microcontrollers & Microprocessors|8-Bit PIC Microcontroller with Full-Speed USB 2.0|wide|Vpp//MCLR/RE3 RA0/AN0 RA1/AN1 RA2/AN2/Vref-/CVref RA3/AN3/Vref+ RA4/T0CKI/C1OUT/RCV RA5/AN4//SS/HLVDIN/C2OUT CK1SPP/AN5/RE0 CK2SPP/AN6/RE1 OESPP/AN7/RE2 VDD VSS OSC1/CLKI RA6/OSC2/CLKO T1OSO/T13CKI/RC0 /UOE/CCP2/T1OSI/RC1 P1A/CCP1/RC2 VUSB SPP0/RD0 SPP1/RD1 SPP2/RD2 SPP3/RD3 VM/D-/RC4 VP/D+/RC5 TX/CK/RC6 SDO/RX/DT/RC7 SPP4/RD4 P1B/SPP5/RD5 P1C/SPP6/RD6 P1D/SPP7/RD7 VSS VDD RB0/AN12/INT0/FLT0/SDI/SDA RB1/AN10/INT1/SCK/SCL RB2/AN8/INT2/VMO RB3/AN9/CCP2/VPO RB4/AN11/KBI0/CSSPP RB5/KBI1/PGM RB6/KBI2/PGC RB7/KBI3/PGD|https://www.microchip.com/en-us/product/PIC18F4550
        PIC32MX250F128B-I/SP|Microcontrollers & Microprocessors|32-Bit MIPS Microcontroller with USB OTG|28-SPDIP||https://www.microchip.com/en-us/product/PIC32MX250F128B
        P8X32A-D40|Microcontrollers & Microprocessors|Parallax Propeller 8-Core 32-Bit Microcontroller|wide|P0 P1 P2 P3 P4 P5 P6 P7 VSS /BOE /RES VDD P8 P9 P10 P11 P12 P13 P14 P15 P16 P17 P18 P19 P20 P21 P22 P23 VSS XI XO VDD P24 P25 P26 P27 P28 P29 P30 P31|https://www.parallax.com/sites/default/files/downloads/P8X32A-Propeller-Datasheet-v1.4.0_0.pdf
        W65C02S6TPG-14|Microcontrollers & Microprocessors|8-Bit CMOS Microprocessor|wide|VPB RDY PHI1O /IRQ MLB /NMI SYNC VDD A0 A1 A2 A3 A4 A5 A6 A7 A8 A9 A10 A11 VSS A12 A13 A14 A15 D7 D6 D5 D4 D3 D2 D1 D0 R/W NC BE PHI2 SOB PHI2O /RES|https://www.westerndesigncenter.com/wdc/documentation/W65C02S.pdf
        W65C22S6TPG-14|Microcontrollers & Microprocessors|Versatile Interface Adapter|wide|VSS PA0 PA1 PA2 PA3 PA4 PA5 PA6 PA7 PB0 PB1 PB2 PB3 PB4 PB5 PB6 PB7 CB1 CB2 VDD /IRQ R/W /CS2 CS1 PHI2 D7 D6 D5 D4 D3 D2 D1 D0 /RES RS3 RS2 RS1 RS0 CA2 CA1|https://www.westerndesigncenter.com/wdc/documentation/W65C22S.pdf
        Z84C0020PEG|Microcontrollers & Microprocessors|Z80 8-Bit CMOS Microprocessor|wide|A11 A12 A13 A14 A15 /CLK D4 D3 D5 D6 VCC D2 D7 D0 D1 /INT /NMI /HALT /MREQ /IORQ /RD /WR /BUSACK /WAIT /BUSRQ /RESET /M1 /RFSH GND A0 A1 A2 A3 A4 A5 A6 A7 A8 A9 A10|
        Z84C2010PEG|Microcontrollers & Microprocessors|Z80 Parallel Input/Output|wide|D2 D7 D6 /CE C//D B//A PA7 PA6 PA5 PA4 GND PA3 PA2 PA1 PA0 /ASTB /BSTB ARDY D0 D1 BRDY IEO /INT IEI CLK VCC PB0 PB1 PB2 PB3 PB4 PB5 PB6 PB7 /RD /IORQ /M1 D5 D4 D3|
        AT89S52-24PU|Microcontrollers & Microprocessors|8-Bit 8051-Architecture Microcontroller with ISP|40-PDIP||
        DS18B20+|Sensors & Miscellaneous|Programmable Resolution 1-Wire Digital Thermometer|TO-92||
        LM35DZ|Sensors & Miscellaneous|Precision Centigrade Analog Temperature Sensor|TO-92||https://www.ti.com/product/LM35
        TMP36GT9Z|Sensors & Miscellaneous|Low-Voltage Analog Temperature Sensor|TO-92||
        A3144EUA-T|Sensors & Miscellaneous|Sensitive Hall-Effect Switch for High-Temperature Operation|3-SIP||
        SS49E|Sensors & Miscellaneous|Linear Ratiometric Hall-Effect Magnetic Sensor|TO-92S||
        MT8870DE|Sensors & Miscellaneous|Integrated DTMF Dual-Tone Multi-Frequency Receiver|narrow|IN+ IN- GS VREF INH PWDN OSC1 OSC2 VSS TOE Q1 Q2 Q3 Q4 STD EST ST/GT VDD|
        HT12E|Sensors & Miscellaneous|2^12 Series Encoder for RF/IR Remote Control Systems|narrow|A0 A1 A2 A3 A4 A5 A6 A7 VSS AD8 AD9 AD10 AD11 /TE OSC2 OSC1 DOUT VDD|https://www.holtek.com/documents/10179/116711/2_12ev120.pdf
        HT12D|Sensors & Miscellaneous|2^12 Series Decoder for RF/IR Remote Control Systems|narrow|A0 A1 A2 A3 A4 A5 A6 A7 VSS D8 D9 D10 D11 DIN OSC2 OSC1 VT VDD|https://www.holtek.com/documents/10179/116711/2_12dv120.pdf
        TSOP4838|Sensors & Miscellaneous|38kHz Infrared Receiver Module for Remote Control Systems|3-Pin Through-Hole||
        MAX706CPA+|Sensors & Miscellaneous|Microprocessor Supervisory Circuit with Watchdog and Reset|narrow|/MR VCC GND PFI /PFO WDI /RST /WDO|
        MCP100-450DI/TO|Sensors & Miscellaneous|Microcontroller Voltage Supervisor / Reset IC|TO-92||https://www.microchip.com/en-us/product/MCP100
        """;
}
