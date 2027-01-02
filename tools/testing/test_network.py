"""A small network for the tests. QEMU sends all frames of the OS to it, over a socket file.

Nothing gets to a real network. There is a gateway, 10.9.0.1, which also gives out addresses
(DHCP), knows names (DNS), and answers echo questions and messages. Connections are in
test_tcp.py. Unlike a real network, it does what the tests ask for, such as losing or damaging
something: see `order`.
"""
import queue
import random
import socket
import struct
import threading

from test_tcp import TCP, Tcp

GATEWAY, OS, SILENT = "10.9.0.1", "10.9.0.77", "10.9.0.99"
OUR_MAC, EVERYBODY = bytes.fromhex("020000000001"), b"\xff" * 6
NAMES = {"gate.test": GATEWAY, "wrong.test": GATEWAY, "silent.test": SILENT, "far.test": "192.0.2.5"}
# The data for each kind of question about dig.test. In it, c00c is a reference to that name.
RECORDS = {
    2: [b"\2ns\xc0\x0c"],
    5: [b"\5other\4test\0"],
    6: [b"\2ns\xc0\x0c\5admin\xc0\x0c" + struct.pack("!5I", 2024, 3600, 600, 86400, 60)],
    15: [b"\0\x0a\4mail\xc0\x0c", b"\0\x14\0"],
    16: [b"\5hello\3a b", b"\4\33[2J"],                     # one that clears a screen
    28: [bytes.fromhex(a) for a in ("20010db8000000000000000000000001", "00" * 15 + "01",
                                    "00" * 16, "20010000000300040005000600070000")],
    33: [b"\0\1\0\2\x13\xc4\3sip\xc0\x0c"],
    257: [b"\0\5issueca.test"],
    65: [b"\0\1\xff"],
}
ARP, IP, ICMP, UDP = 0x0806, 0x0800, 1, 17


def number(address):
    return socket.inet_aton(address)


def checksum(data):
    data += b"\0" * (len(data) % 2)
    total = sum(struct.unpack(f"!{len(data) // 2}H", data))
    while total >> 16:
        total = (total & 0xffff) + (total >> 16)
    return total ^ 0xffff


def ip_packet(protocol, data, source=GATEWAY, to=OS, part=0, options=b""):
    header = struct.pack("!BBHHHBBH4s4s", 0x45 + len(options) // 4, 0,
                         20 + len(options) + len(data), 1, part, 64, protocol, 0,
                         number(source), number(to)) + options
    return header[:10] + struct.pack("!H", checksum(header)) + header[12:] + data


def sum_with_addresses(protocol, data, source, to):
    return checksum(number(source) + number(to) + struct.pack("!HH", protocol, len(data)) + data)


def udp_packet(data, port, to_port, source=GATEWAY, to=OS, **more):
    length = 8 + len(data)
    start = struct.pack("!HHH", port, to_port, length)
    around = number(source) + number(to) + struct.pack("!HH", UDP, length)
    sum_ = checksum(around + start + b"\0\0" + data) or 0xffff
    return ip_packet(UDP, start + struct.pack("!H", sum_) + data, source, to, **more)


def echo_packet(kind, name, count, data, **more):
    start = struct.pack("!HH", name, count) + data
    sum_ = checksum(bytes([kind, 0, 0, 0]) + start)
    return ip_packet(ICMP, bytes([kind, 0]) + struct.pack("!H", sum_) + start, **more)


def long_answer(data):
    """What the name server sends over a connection, and whether the connection ends after it"""
    name = data[13:13 + data[12]].decode()
    texts = [b"\x5a" + b"%03d" % i + b"x" * 87 for i in range(620)]
    facts = b"".join(b"\xc0\x0c" + struct.pack("!HHIH", 16, 1, 60, len(t)) + t for t in texts)
    start = data[:2] + struct.pack("!HHHHH", 0x8180, 1, len(texts), 0, 0)
    question = data[12:data.index(0, 12) + 5]
    answer = start + question + facts
    answer = struct.pack("!H", len(answer)) + answer
    match name:
        case "long":
            return answer, False                        # The OS has to end it.
        case "long-ends":
            return answer[:5000], True
        case "long-wrong":                              # an answer to another question
            return answer[:2] + bytes([answer[2] ^ 1]) + answer[3:], True
        case "long-short":
            return b"\0\3abc", True
        case _:
            return b"", False


class Network:
    def __init__(self, folder):
        self.path, self.os_path = f"{folder}/net-peer", f"{folder}/net-os"
        self.flags = ["-netdev", f"dgram,id=net,local.type=unix,local.path={self.os_path},"
                      f"remote.type=unix,remote.path={self.path}",
                      "-device", "virtio-net-pci,netdev=net"]
        self.os_mac = EVERYBODY
        self.lose = 0               # how many frames from the OS to ignore
        self.asked = 0              # how often it asked for names
        self.reports = {}           # where to send what an echo brought back
        self.random = random.Random(1)
        self.tcp = Tcp(lambda *packet: self.send(ip_packet(*packet)), sum_with_addresses)
        self.tcp.name_server = long_answer
        self.lock = threading.Lock()                    # for the connections

    def start(self):
        from pathlib import Path
        Path(self.path).unlink(missing_ok=True)
        self.socket = socket.socket(socket.AF_UNIX, socket.SOCK_DGRAM)
        self.socket.bind(self.path)
        # Sending waits while the OS is busy. This has to go on reading then, or both could
        # wait for each other.
        self.to_send = queue.Queue()
        for task in self.listen, self.send_all:
            threading.Thread(target=task, daemon=True).start()

    def listen(self):
        while True:
            frame = self.socket.recv(4096)
            if self.lose:
                self.lose -= 1
                continue
            self.os_mac = frame[6:12]
            kind, = struct.unpack("!H", frame[12:14])
            if kind == ARP:
                self.arp(frame[14:])
            elif kind == IP:
                self.ip(frame[14:])

    def send(self, data, kind=IP, to=None):
        frame = (to or self.os_mac) + OUR_MAC + struct.pack("!H", kind) + data
        self.to_send.put(frame.ljust(60, b"\0"))

    def send_all(self):
        while True:
            try:
                frame = self.to_send.get(timeout=.02)
            except queue.Empty:
                with self.lock:
                    self.tcp.tick()
                continue
            try:
                self.socket.sendto(frame, self.os_path)
            except OSError:
                pass                # The OS is off.

    def arp(self, data):
        kind, = struct.unpack("!H", data[6:8])
        wanted = socket.inet_ntoa(data[24:28])
        if kind == 1 and wanted == GATEWAY:
            self.send(data[:6] + b"\0\2" + OUR_MAC + data[24:28] + data[8:18], ARP)

    def ip(self, packet):
        """What is wrong here is ignored, and then a test fails for lack of an answer."""
        size = struct.unpack("!H", packet[2:4])[0]
        if checksum(packet[:20]) or packet[0] != 0x45 or size > len(packet):
            return
        source, to = (socket.inet_ntoa(packet[i:i + 4]) for i in (12, 16))
        data = packet[20:size]
        if packet[9] == ICMP and not checksum(data):
            name, count = struct.unpack("!HH", data[4:8])
            if data[0] == 8 and to != SILENT:
                self.send(echo_packet(0, name, count, data[8:], source=to, to=source))
            elif data[0] == 0 and (name, count) in self.reports:
                wanted, port = self.reports.pop((name, count))
                self.answer(b"echo is right" if data[8:] == wanted else b"echo is wrong", port)
        elif packet[9] == TCP and to != SILENT:
            with self.lock:
                self.tcp.arrived(data, source, to)
        elif packet[9] == UDP:
            port, to_port, length = struct.unpack("!HHH", data[:6])
            around = packet[12:20] + struct.pack("!HH", UDP, length)
            if length != len(data) or checksum(around + data):
                return
            if to_port == 67:
                self.dhcp(data[8:])
            elif to_port == 53:
                self.dns(data[8:], port)
            elif to_port == 7:
                self.send(udp_packet(data[8:], 7, port, source=to, to=source))
            elif to_port == 9:
                self.order(data[8:].decode(), port)

    def answer(self, text, port):
        self.send(udp_packet(text, 9, port))

    def dhcp(self, data):
        kind = data[242]
        if kind not in (1, 3):
            return
        kind = 2 if kind == 1 else 5
        options = b"\x35\1" + bytes([kind]) + b"\0\x36\4" + number(GATEWAY) + \
            b"\1\4\xff\xff\xff\0\3\4" + number(GATEWAY) + b"\6\4" + number(GATEWAY) + \
            b"\x33\4\0\0\x0e\x10\xff"
        answer = b"\2" + data[1:16] + number(OS) + data[20:236] + data[236:240] + options
        self.send(udp_packet(answer, 67, 68, to="255.255.255.255"), to=EVERYBODY)

    def dns(self, data, port):
        at, parts = 12, []
        while data[at]:
            parts.append(data[at + 1:at + 1 + data[at]].decode())
            at += 1 + data[at]
        name, question = ".".join(parts), data[12:at + 5]
        wanted, = struct.unpack("!H", data[at + 1:at + 3])

        def reply(facts, code=0, extra=b"", others=0, more=0):
            start = data[:2] + struct.pack("!HHHHH", 0x8180 + code, 1, facts, others, more)
            self.send(udp_packet(start + question + extra, 53, port))

        def fact(kind, content, owner=b"\xc0\x0c"):
            return owner + struct.pack("!HHIH", kind, 1, 60, len(content)) + content
        self.asked += 1
        if name == "slow.test" and self.asked % 2:
            return                  # It has to ask again.
        if name == "dig.test" and wanted == 255:                 # all lists
            room = b"\0" + struct.pack("!HHIH", 41, 1232, 0, 0)
            reply(1, 0, fact(1, number(GATEWAY)) + fact(2, RECORDS[2][0])
                  + room + fact(1, number(OS), b"\2ns\xc0\x0c"), 1, 2)
        elif name == "dig.test" and wanted in RECORDS:
            reply(len(RECORDS[wanted]), 0, b"".join(fact(wanted, r) for r in RECORDS[wanted]))
        elif name == "strange.test":                            # not what was asked for
            reply(1, 0, fact(65, RECORDS[65][0]))
        elif name == "1.0.9.10.in-addr.arpa" and wanted == 12:
            reply(1, 0, fact(12, b"\4gate\4test\0"))
        elif name == "circle.test":                             # a name that contains itself
            reply(1, 0, fact(5, b"\1a\xc0" + bytes([12 + len(question) + 12])))
        elif name == "short.test":                              # less data than its text says
            reply(1, 0, fact(16, b"\xc8only"))
        elif name.startswith("long"):                           # see long_answer
            reply(1, 0x200, fact(1, number(GATEWAY)))
        elif name == "refused.test":
            reply(0, 5)
        elif name == "alias.test":    # another name first, then its address
            other = b"\4gate\xc0" + bytes([12 + len("alias") + 1])
            reply(2, 0, fact(5, other) + fact(1, number(GATEWAY), b"\4gate\4test\0"))
        elif name == "cut.test":    # says that there is more than there is
            reply(3, 0, b"\xc0\x0c\0\1")
        elif name == "loop.test":   # a name without an end
            reply(1, 0, b"\x3f" * 400)
        elif name == "nothing.test":
            reply(0)
        elif name in NAMES or name == "slow.test":
            reply(1, 0, fact(1, number(NAMES.get(name, GATEWAY))))
        else:
            reply(0, 3)

    def order(self, text, port):
        """What a test wants. All answers come from port 9."""
        what, _, value = text.partition(" ")
        if what.startswith("tcp-"):
            with self.lock:
                self.answer((self.tcp.order(what, value) or "done").encode(), port)
            return
        good = udp_packet(b"the good one", 9, port)
        if what == "lose":
            self.lose = int(value)
        elif what == "echo":        # asks the OS for an echo, with so many bytes
            data = self.random.randbytes(int(value))
            self.reports[0x1234, 5] = data, port
            self.send(echo_packet(8, 0x1234, 5, data))
        elif what == "many":
            for i in range(int(value)):
                self.answer(b"message %d" % i, port)
        elif what == "bad":         # none of these may arrive
            for at in (28, 26, 10, 20 + 6, len(good) - 1):     # data, checksums
                damaged = bytearray(good)
                damaged[at] ^= 0x10
                self.send(bytes(damaged))
            self.send(good[:-20])                               # too short
            self.send(udp_packet(b"a part", 9, port, part=0x2000))
            self.send(udp_packet(b"for another", 9, port, to=SILENT))
            self.send(udp_packet(b"too long", 9, port)[:24] + b"\xff\xff" + good[26:])
            self.send(good, 0x86dd)
            self.send(good)
        elif what == "options":
            self.send(udp_packet(b"with options", 9, port, options=b"\1" * 8))
        elif what == "random":      # frames that are damaged anywhere
            kinds = [good, echo_packet(8, 1, 1, b"x" * 50),
                     b"\0\1\x08\0\6\4\0\1" + OUR_MAC + number(GATEWAY)
                     + bytes(6) + number(OS)]
            for i in range(int(value)):
                data = bytearray(kinds[i % 3])
                for _ in range(self.random.randrange(1, 6)):
                    data[self.random.randrange(len(data))] = self.random.randrange(256)
                if data[:1] == b"\x45" and i % 2:              # so that more of it is read
                    data[10:12] = b"\0\0"
                    data[10:12] = struct.pack("!H", checksum(bytes(data[:20])))
                self.send(bytes(data[:self.random.randrange(1, len(data) + 1)]
                                if i % 5 == 0 else data), ARP if i % 3 == 2 else IP)
