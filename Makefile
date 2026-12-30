CC      := gcc
LD      := ld
OBJCOPY := objcopy
NASM    := nasm
QEMU    := qemu-system-x86_64

# UEFI firmware shipped with QEMU. Override for other distributions.
OVMF_CODE ?= /usr/share/qemu/edk2-x86_64-code.fd
OVMF_VARS ?= /usr/share/qemu/edk2-i386-vars.fd

B := build

# No SSE (interrupt handlers do not save it) and no red zone (interrupts would
# overwrite it). The rest turns off features that need a C runtime.
CFLAGS := -std=gnu11 -O2 -g -Wall -Wextra -Werror \
          -ffreestanding -fpie -fvisibility=hidden -mno-red-zone \
          -mgeneral-regs-only -fno-stack-protector -fcf-protection=none \
          -fno-asynchronous-unwind-tables -fwrapv -MMD -MP

OBJS := $(patsubst src/%.c,$(B)/%.o,$(wildcard src/*.c)) \
        $(patsubst src/%.asm,$(B)/%.asm.o,$(wildcard src/*.asm))

QEMUFLAGS := -machine q35 -m 1G -net none -no-reboot \
             -drive if=pflash,format=raw,readonly=on,file=$(OVMF_CODE) \
             -drive if=pflash,format=raw,file=$(B)/vars.fd \
             -drive format=raw,file=fat:rw:$(B)/esp
ifneq ($(wildcard /dev/kvm),)
QEMUFLAGS += -accel kvm -accel tcg
endif

EFI := $(B)/esp/EFI/BOOT/BOOTX64.EFI

.PHONY: all run test clean
all: $(EFI)

run: $(EFI) $(B)/vars.fd
	$(QEMU) $(QEMUFLAGS) -serial stdio

test: $(EFI) $(B)/vars.fd
	QEMU="$(QEMU)" tools/boot-test.sh $(B)/serial.log $(QEMUFLAGS)

$(EFI): $(B)/kernel.elf
	@mkdir -p $(@D)
	$(OBJCOPY) -j .text -j .rodata -j .data -j .rela -j .reloc \
	    --strip-all --output-target=efi-app-x86_64 $< $@

$(B)/kernel.elf: $(OBJS) linker.ld
	$(LD) -pie --no-dynamic-linker -nostdlib -z noexecstack \
	    -z max-page-size=4096 --no-undefined -T linker.ld -o $@ $(OBJS)

$(B)/%.o: src/%.c Makefile | $(B)
	$(CC) $(CFLAGS) -c $< -o $@

$(B)/%.asm.o: src/%.asm Makefile | $(B)
	$(NASM) -f elf64 -g -o $@ $<

$(B)/core.asm.o: src/core.fs src/ui.fs src/gui.fs

$(B)/vars.fd: | $(B)
	cp $(OVMF_VARS) $@
	chmod u+w $@

$(B):
	mkdir -p $@

clean:
	rm -rf $(B)

-include $(OBJS:.o=.d)
