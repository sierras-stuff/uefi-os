; Drawing and the mouse

ADDRESS "in-desktop", in_desktop, in_desktop

CODE "canvas?", canvas_question
    ccall graphics_canvas_in_use
    flag
    dpush rax
    ret
END_CODE

CODE "box", box                 ; colour x y width height --
    dpop r8
    dpop rcx
    dpop rdx
    dpop rsi
    dpop rdi
    ccall graphics_box
    ret
END_CODE

CODE "draw-text", draw_text     ; text length colour x y --
    dpop r8
    dpop rcx
    dpop rdx
    dpop rsi
    dpop rdi
    ccall graphics_text
    ret
END_CODE

CODE "canvas", canvas
    dpop rax
    xor edi, edi
    test rax, rax
    setnz dil
    ccall graphics_use_canvas
    test al, al
    jz .failed
    ret
.failed:
    FAIL "there is no screen, or no memory for a canvas"
END_CODE

CODE "show", show
    ccall graphics_show
    ret
END_CODE

CODE "mouse", mouse             ; -- x y buttons
    ccall mouse_state           ; x and y come in rax, buttons in edx
    movsxd rcx, eax
    dpush rcx
    sar rax, 32
    dpush rax
    mov edx, edx
    dpush rdx
    ret
END_CODE

CODE "mouse-wheel", mouse_wheel
    ccall mouse_wheel
    movsxd rax, eax
    dpush rax
    ret
END_CODE
