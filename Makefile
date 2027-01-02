CC      := gcc
LD      := ld
OBJCOPY := objcopy
NASM    := nasm
QEMU    := qemu-system-x86_64

# UEFI firmware shipped with QEMU. Override for other distributions.
OVMF_CODE ?= /usr/share/qemu/edk2-x86_64-code.fd
OVMF_VARS ?= /usr/share/qemu/edk2-i386-vars.fd

# The files in this folder are on a disk in the OS, which also saves its files there. Changes come back
# when the OS ends (see tools/run-shared.py).
SHARED ?= shared

# The data disk of "make run" (see doc/data.html). It is created once, and nothing here replaces or deletes
# it. The file only takes as much room as what has been written.
DATA ?= data.img
DATA_MEGABYTES ?= 1024

B := build

# No SSE (interrupt handlers do not save it) and no red zone (interrupts would
# overwrite it). The rest turns off features that need a C runtime, such as the checks that some compilers add to memcpy.
CFLAGS := -std=gnu11 -O2 -g -Wall -Wextra -Werror -U_FORTIFY_SOURCE \
          -ffreestanding -fpie -fvisibility=hidden -mno-red-zone \
          -mgeneral-regs-only -fno-stack-protector -fcf-protection=none \
          -fno-asynchronous-unwind-tables -fwrapv -MMD -MP -Isrc/kernel

# Every .c and .asm file in a folder of src/kernel/ is part of the kernel. Includes
# are written from there, as in "memory/paging.h".
OBJS := $(patsubst src/kernel/%.c,$(B)/%.o,$(wildcard src/kernel/*/*.c)) \
        $(patsubst src/kernel/%.asm,$(B)/%.asm.o,$(wildcard src/kernel/*/*.asm))

# The memory of the computer, how many processors it has, and how QEMU runs it: kvm uses the
# real processor, and tcg imitates one, which is slower but works everywhere.
MEMORY ?= 1G
PROCESSORS ?= 4
ifneq ($(wildcard /dev/kvm),)
ACCEL ?= kvm
endif
ACCEL ?= tcg

# The network of "make run": QEMU stands between the OS and the network of this computer, so
# the OS can reach others but not the reverse. NETWORK= turns it off. Tests have their own.
NETWORK ?= -nic user,model=virtio-net-pci

# The disk that the OS starts from. The tests change only a temporary copy.
BOOT := $(B)/boot.img
test learn: BOOT_OPTIONS := ,snapshot=on

# The IOMMU keeps the devices of drivers in user mode to the memory of these drivers. IOMMU=amd has the kind of AMD
# computers, which needs QEMU 10.2. IOMMU= leaves it out. QEMU only applies it to the network card with the last two options.
IOMMU ?= intel
IOMMU_intel := -device intel-iommu,intremap=off
IOMMU_amd := -device amd-iommu,dma-remap=on
IOMMU_OPTIONS = $(if $(IOMMU),$(or $(IOMMU_$(IOMMU)),$(error IOMMU can be intel, amd or nothing)) \
         -global virtio-net-pci.iommu_platform=on -global virtio-net-pci.disable-legacy=on)

# The library crypto needs the instruction rdrand, which the default processor of QEMU does not have.
QEMUFLAGS = -machine q35 $(IOMMU_OPTIONS) -m $(MEMORY) -smp $(PROCESSORS) -accel $(ACCEL) -cpu qemu64,+rdrand -net none -rtc base=localtime \
             -drive if=pflash,format=raw,readonly=on,file=$(OVMF_CODE) \
             -drive if=pflash,format=raw,file=$(B)/vars.fd \
             -drive format=raw,file=$(BOOT)$(BOOT_OPTIONS)

EFI := $(B)/esp/EFI/BOOT/BOOTX64.EFI

# The kernel contains only the parts of Forth that core.asm lists. It loads the others from
# this folder next to it, in the order of load.fs.
FORTH := $(B)/esp/forth
KERNEL_FORTH := $(shell sed -n 's/.*incbin "\(.*\)"/\1/p' src/kernel/forth/core.asm)
DISK_FORTH := $(filter-out $(KERNEL_FORTH),$(wildcard src/*.fs src/*/*.fs src/*/*/*.fs))
PROGRAMS := $(wildcard applications/*/*/*.* drivers/*/*.* libraries/*/*.*)

.PHONY: all run stick release test learn doc site clean
all: $(BOOT) doc

run: $(BOOT) $(B)/vars.fd $(DATA)
	tools/run-shared.py $(SHARED) $(B)/shared -- \
	    $(QEMU) $(QEMUFLAGS) $(NETWORK) \
	    -drive format=raw,file=$(B)/shared.img -drive format=raw,file=$(DATA) -serial stdio

# An image for a USB stick, from which a real computer can start. It also has a place for files, of this size.
STICK_MEGABYTES ?= 1024
stick: $(BOOT)
	tools/make-stick.py $(B)/esp $(B)/stick.img $(STICK_MEGABYTES)

# The files that GitHub offers for download (.github/workflows/stick.yml): an image for new sticks, and for older ones
# everything that is on the partition with the system, without settings.
release: stick
	rm -f $(B)/uefi-os-update.zip
	gzip -9nc $(B)/stick.img > $(B)/uefi-os-stick.img.gz
	python3 -m zipfile -c $(B)/uefi-os-update.zip $(B)/esp/*

$(DATA):
	tools/data_disk.py create $@ $(DATA_MEGABYTES)

COMMA := ,

# With this one, the OS has to enlarge everything, as it has no mode with fewer pixels in the same shape.
# The firmware gets settings of its own for it. It stores every change of the graphics card, and once the file is
# full, each start takes many seconds.
LARGE_SCREEN = -vga none -device VGA,xres=3000,yres=2000,vgamem_mb=64

# TESTS="files editor" runs only these files of tests/.
test: $(BOOT) $(B)/vars.fd doc
	rm -rf $(B)/test-shared*
	tools/testing/make-fat.py $(B)
	tools/run-shared.py $(B)/test-shared $(B)/test-shared -- \
	    tools/testing/run-tests.py $(B)/serial.log $(TESTS) -- $(QEMU) $(QEMUFLAGS) \
	    $(foreach N,fat12 fat16 fat32 test-shared test-data,-drive format=raw$(COMMA)file=$(B)/$(N).img) \
	    -drive if=none,id=nvme,format=raw,file=$(B)/test-nvme.img -device nvme,serial=1,drive=nvme
	tools/testing/check-disks.py $(B)
	tools/testing/check-boot.py $(B) -- $(QEMU) $(QEMUFLAGS)
	$(CC) -std=gnu11 -Wall -Wextra -Werror -Isrc/kernel -o $(B)/check-screen \
	    tools/testing/check-screen.c src/kernel/boot/screen.c src/kernel/boot/settings.c
	$(B)/check-screen
	rm -f $(B)/large-screen.img
	tools/data_disk.py create $(B)/large-screen.img 32
	cp $(OVMF_VARS) $(B)/large-screen.fd
	chmod u+w $(B)/large-screen.fd
	tools/testing/run-tests.py $(B)/large-screen.log graphics widgets menu settings -- \
	    $(QEMU) $(subst vars.fd,large-screen.fd,$(QEMUFLAGS)) $(LARGE_SCREEN) \
	    -drive format=raw,file=$(B)/large-screen.img
	tools/testing/check-usb.py $(B) $(OVMF_VARS) -- $(QEMU) $(QEMUFLAGS)
	$(MAKE) --no-print-directory learn

# QEMU itself answers in this network, and "restrict" keeps everything away from the real one.
LEARN_NETWORK = -nic user,model=virtio-net-pci,restrict=on

# Types the examples of learn/ and doc/words/ into the OS. LESSONS="numbers words/stack" checks only these pages.
learn: $(BOOT) $(B)/vars.fd doc
	rm -f $(B)/learn-data.img
	tools/data_disk.py create $(B)/learn-data.img 32
	tools/testing/check-lessons.py $(B)/learn.log $(LESSONS) -- $(QEMU) $(QEMUFLAGS) \
	    -drive format=raw,file=$(B)/learn-data.img $(LEARN_NETWORK)

# Checks the pages in doc/ and learn/ against the source, which they link to, and makes
# doc/source/ from it.
doc:
	tools/make-docs.py

# The web site. GitHub runs the same script with the real address (.github/workflows/pages.yml).
site: doc
	rm -rf $(B)/site
	tools/make-site.py $(B)/site http://localhost:8000

$(EFI): $(B)/kernel.elf
	@mkdir -p $(@D)
	$(OBJCOPY) -j .text -j .rodata -j .data -j .rela -j .reloc \
	    --strip-all --output-target=efi-app-x86_64 $< $@

# All are copied anew, so that none stays there that has been removed. load.fs is
# the last one, because its time says when this was done. The folders are in the list as they change
# when a file is removed. The text for the word HELP comes from the word reference.
$(FORTH)/load.fs: $(DISK_FORTH) $(PROGRAMS) tools/make-help.py doc/words.html $(wildcard doc/words/*.html) $(wildcard src src/*/ src/*/*/ applications applications/*/ applications/*/*/ drivers drivers/*/ libraries libraries/*/) src/kernel/forth/core.asm Makefile
	rm -rf $(FORTH)
	for f in $(filter-out load.fs,$(DISK_FORTH:src/%=%)); do \
	    install -D -m 644 src/$$f $(FORTH)/$$f || exit 1; done
	for f in $(PROGRAMS); do install -D -m 644 $$f $(FORTH)/$$f || exit 1; done
	tools/make-help.py $(FORTH)/help.txt
	install -m 644 src/load.fs $@

# The application Web shows the documentation and the lessons from the disk. The pages with the source code are made here, without
# the checks of "make doc", so that a page that needs an update does not prevent a test.
PAGES := $(wildcard doc/*.* doc/words/*.html doc/images/*.* learn/*.* learn/images/*.*)
SOURCES := $(wildcard src/*.* src/*/*.* src/*/*/*.* src/*/*/*/*.* tests/*.* tests/*/*.* tools/*.* tools/*/*.*) $(PROGRAMS) src/kernel/linker.ld
$(B)/pages/made: $(PAGES) $(SOURCES) Makefile
	rm -rf $(B)/pages
	tools/make-docs.py --pages $(B)/pages
	touch $@

# This also undoes what the OS has changed on that disk. The backgrounds are images for the desktop.
BACKGROUNDS := $(wildcard resources/backgrounds/*.jpg)
$(BOOT): $(EFI) $(FORTH)/load.fs $(B)/pages/made $(BACKGROUNDS) resources/backgrounds resources/authorities/authorities.der tools/make-boot.py tools/fat.py
	rm -rf $(B)/esp/doc $(B)/esp/learn
	cp -r $(B)/pages/doc $(B)/pages/learn $(B)/esp/
	rm -rf $(B)/esp/backgrounds
	install -D -m 644 -t $(B)/esp/backgrounds $(BACKGROUNDS)
	install -D -m 644 -t $(B)/esp/authorities resources/authorities/authorities.der
	tools/make-boot.py $(B)/esp $@

$(B)/kernel.elf: $(OBJS) src/kernel/linker.ld
	$(LD) -pie --no-dynamic-linker -nostdlib -z noexecstack \
	    -z max-page-size=4096 --no-undefined -T src/kernel/linker.ld -o $@ $(OBJS)

$(B)/%.o: src/kernel/%.c Makefile
	@mkdir -p $(@D)
	$(CC) $(CFLAGS) -c $< -o $@

$(B)/%.asm.o: src/kernel/%.asm Makefile
	@mkdir -p $(@D)
	$(NASM) -f elf64 -g -o $@ $<

$(B)/forth/core.asm.o: $(KERNEL_FORTH)
$(B)/forth/words.asm.o: $(wildcard src/kernel/forth/words/*.asm)

$(B)/vars.fd: | $(B)
	cp $(OVMF_VARS) $@
	chmod u+w $@

$(B):
	mkdir -p $@

# The disk with the shared folder is in there while the OS runs. If that was cut off, it has
# changes that are nowhere else.
clean:
	@if [ -e $(B)/shared.json ]; then \
	    echo "$(B)/shared.img is in use or has changes. \"make run\" brings them back."; exit 1; fi
	rm -rf $(B) doc/source

-include $(OBJS:.o=.d)
