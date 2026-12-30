; Arithmetic, bits and comparing

%macro BINARY 3                 ; name, label, instruction
CODE %1, %2
    dpop rax
    %3 [rbp], rax
    ret
END_CODE
%endmacro

BINARY "+", add, add
BINARY "-", subtract, sub

CODE "*", multiply
    dpop rax
    imul rax, [rbp]
    mov [rbp], rax
    ret
END_CODE

; Division rounds towards zero.
%macro DIVIDE 5     ; name, label, how to extend rax, instruction, result
CODE %1, %2
    dpop rcx
    mov rax, [rbp]
    %3
    %4 rcx
    mov [rbp], %5
    ret
END_CODE
%endmacro

DIVIDE "/", divide, cqo, idiv, rax
DIVIDE "mod", mod, cqo, idiv, rdx
DIVIDE "u/", u_divide, {xor edx, edx}, div, rax
DIVIDE "umod", u_mod, {xor edx, edx}, div, rdx

; a b c -- remainder a*b/c, with a 128-bit product
CODE "*/mod", star_slash_mod
    dpop rcx
    dpop rax
    imul qword [rbp]
    idiv rcx
    mov [rbp], rdx
    dpush rax
    ret
END_CODE

CODE "negate", negate
    neg qword [rbp]
    ret
END_CODE

BINARY "and", and, and
BINARY "or", or, or
BINARY "xor", xor, xor

CODE "invert", invert
    not qword [rbp]
    ret
END_CODE

; The CPU uses only six bits of the count.
%macro SHIFT 3                  ; name, label, instruction
CODE %1, %2
    dpop rcx
    mov rax, [rbp]
    %3 rax, cl
    cmp rcx, 64
    jb .done
    xor eax, eax
.done:
    mov [rbp], rax
    ret
END_CODE
%endmacro

SHIFT "lshift", lshift, shl
SHIFT "rshift", rshift, shr

CODE "2/", 2_slash
    sar qword [rbp], 1
    ret
END_CODE

; Comparison. True is -1, so that the bitwise words also work on flags.
%macro COMPARE 3                ; name, label, condition
CODE %1, %2
    dpop rcx
    cmp [rbp], rcx
    set%3 al
    flag
    mov [rbp], rax
    ret
END_CODE
%endmacro

COMPARE "=", equal, e
COMPARE "<>", not_equal, ne
COMPARE "<", less, l
COMPARE ">", greater, g
COMPARE "u<", u_less, b
COMPARE "u>", u_greater, a

CODE "0=", zero_equal
    cmp qword [rbp], 0
    sete al
    flag
    mov [rbp], rax
    ret
END_CODE

CODE "0<", zero_less
    sar qword [rbp], 63
    ret
END_CODE
