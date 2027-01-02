\ Random numbers that nobody can guess. Keys are only as good as these, so there is no replacement if the processor cannot make any.
\
\   random-numbers? ( -- flag )              -- whether the processor can
\   address length random-bytes

code random-numbers? ( -- flag )
  mov eax, 1
  cpuid
  shr ecx, 30
  and ecx, 1
  neg rcx
  dpush rcx
  ret
end-code

code hardware-random ( -- n flag ) \ The flag is false if there was no number in time.
  mov ecx, 100
.again:
  db $48, $0f, $c7, $f0                  ; rdrand rax, which sets the carry flag if it has worked
  jc .done
  pause
  dec ecx
  jnz .again
  xor eax, eax
.done:
  neg rcx
  sbb rcx, rcx
  dpush rax
  dpush rcx
  ret
end-code

variable last-random

\ Some processors always return the same number after an error. Two equal ones would otherwise come once in 2^64 times.
: random-number ( -- n )
  hardware-random 0= abort" the processor returns no random numbers"
  dup last-random @ = abort" the random numbers of this processor repeat themselves"
  dup last-random ! ;

8 buffer: random-cell

: random-bytes { address length | part -- }
  random-numbers? 0= abort" this processor cannot make random numbers"
  begin length 0> while
    length 8 min to part
    random-number random-cell !  random-cell address part move
    address part + to address  length part - to length
  repeat
  0 random-cell ! ;

export random-bytes random-numbers?
