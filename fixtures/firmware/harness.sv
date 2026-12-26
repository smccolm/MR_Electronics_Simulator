module fixture(input logic gpio19, button, output logic led, feedback);
    assign led = ~gpio19;
    assign feedback = gpio19 ^ button;
endmodule

module harness;
    logic [3:0] samples [0:19];
    logic gpio19, button, led, feedback;
    fixture dut(.*);
    initial begin
        $readmemb("pins.mem", samples);
        for(int i = 0; i < 20; i++) begin
            {gpio19, button} = samples[i][3:2];
            #1;
            if ({led, feedback} !== samples[i][1:0]) $fatal(1, "Mismatch at %0d", i);
        end
        $display("VERILATOR_PIN_MATCH 20");
        $finish;
    end
endmodule
