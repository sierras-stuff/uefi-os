; What kernel.fs, the first file in Forth, needs before it can define words like these itself

PROCEDURE ",", comma, comma, 1
PROCEDURE "compile,", compile_comma, compile_word, 1
PROCEDURE "claim-wordlist", claim_wordlist, claim_wordlist, 1   ; before adding to it
PROCEDURE "(create)", create, create_parsed, 1  ; code "name" --, a word of the kind that has this code
FUNCTION "'", tick, parse_word, 0
FUNCTION "(parse)", parse, parse, 2             ; delimiter address-for-length -- text
FUNCTION "(parse-name)", parse_name, parse_name, 1      ; address-for-length -- text

CODE "(kernel-names)", kernel_names             ; the last of what NAME and EXTERN list
    mov rax, [all_names]
    dpush rax
    ret
END_CODE
