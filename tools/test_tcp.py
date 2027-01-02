"""TCP for the test network: the other side of the connections that the tests open.

What it does depends on the port (see `Peer`). It is much simpler than a real one, but strict: what
the OS must not do is collected in `wrong`, which a test can ask for. `trouble` makes the network
lose, repeat, delay and damage segments in both directions.
"""
import random
import struct
import time

from test_pages import answer
import test_tls

END, START, RESET, PUSH, CONFIRM = 1, 2, 4, 8, 16
TCP = 6
SIZE, WINDOW = 1000, 5000           # not round, and small, so that the OS has to wait
PATTERN = bytes(i * 7 % 256 for i in range(100000))
PORTS = {
    4: "says nothing at all",
    5: "breaks the connection off after the first text",
    6: "has no room at first, and does not say when it has",
    7: "sends everything back, and ends when the OS does",
    8: "never ends",
    13: "sends a line and ends",
    19: "sends 100000 bytes and ends",
    20: "sends parts in the wrong order, and only once",
    53: "is a name server",
    80: "is a web server, see test_pages.py",
    **test_tls.PORTS,
}


def ahead(a, b):
    """How far a is after b. The numbers have 32 bits and go on with 0."""
    return (a - b + 0x80000000) % 0x100000000 - 0x80000000


class Peer:
    def __init__(self, tcp, key, number, size):
        self.tcp, self.key, self.port = tcp, key, key[1]
        self.size = min(size, SIZE)
        self.expected = (number + 1) % 2 ** 32
        self.got = 0                # bytes of text
        self.first = self.confirmed = self.next = 0xfffffff0        # soon goes on with 0
        self.out, self.ending, self.room = b"", False, 0
        self.asked = b""            # of the web server
        self.connected = self.they_ended = False
        self.window = 0 if self.port == 6 else WINDOW
        self.opened = self.moved = time.time()
        self.secure = test_tls.Secure(self.port) if self.port in test_tls.PORTS else None

    def send(self, flags, number=None, data=b"", **more):
        self.tcp.send(self.key, flags, self.next if number is None else number, self.expected,
                      self.window, data, **more)

    def last(self):                 # the number after all that this side has to send
        return (self.first + 1 + len(self.out) + self.ending) % 2 ** 32

    def start(self):
        self.next = (self.first + 1) % 2 ** 32
        # A kind of option that the OS does not know comes first.
        self.send(START | CONFIRM, self.first, options=b"\1\3\3\0\2\4" + struct.pack("!H", SIZE)
                  + b"\0\0")

    def receive(self, flags, number, confirms, window, data):
        if flags & RESET:
            self.tcp.forget(self, "reset")
            return
        if flags & START:
            self.start()
            return
        if ahead(confirms, self.next) > 0 and ahead(confirms, self.last()) > 0:
            self.tcp.wrong.append("confirms what was not sent")
            return
        if not self.connected:
            self.connected, self.confirmed = True, confirms
            self.begin()
        if ahead(confirms, self.confirmed) >= 0:
            if confirms != self.confirmed:
                self.confirmed, self.moved = confirms, time.time()
                if ahead(self.next, confirms) < 0:
                    self.next = confirms
            self.room = window
        if data or flags & END:
            self.take(flags, number, data)
        self.send_more()
        if self.they_ended and self.ending and self.confirmed == self.last():
            self.tcp.forget(self, "closed")

    def take(self, flags, number, data):
        # One byte more is allowed, to ask whether there is room.
        if ahead(number, self.expected) + len(data) > max(self.window, 1):
            self.tcp.wrong.append("sends more than there is room for")
        if len(data) > self.size:
            self.tcp.wrong.append("sends a segment that is too long")
        if self.port == 6 and time.time() - self.opened > .5:
            self.window = WINDOW
        skip = -ahead(number, self.expected)
        if 0 <= skip <= len(data) and self.window and not self.they_ended:
            new = data[skip:]
            self.expected = (self.expected + len(new)) % 2 ** 32
            self.got += len(new)
            if new:
                self.text(new)
            if flags & END:
                self.expected = (self.expected + 1) % 2 ** 32
                self.they_ended = True
                self.ending = self.port != 8
        if self.port != 5:
            self.send(CONFIRM)

    def begin(self):
        if self.port == 13:
            self.out, self.ending = b"hello from port 13\n", True
        elif self.port == 19:
            self.out, self.ending = PATTERN, True
        elif self.port == 20:
            text = b"one two three "
            for start, end in (8, 14), (4, 8), (6, 12), (0, 5):
                self.send(CONFIRM, (self.first + 1 + start) % 2 ** 32, text[start:end])
            self.out, self.next = text, (self.first + 1 + len(text)) % 2 ** 32
            self.send(CONFIRM | END)
            self.ending, self.next = True, (self.next + 1) % 2 ** 32

    def text(self, data):
        if self.port in (6, 7):
            self.out += data
        elif self.secure and not self.ending:
            more, self.ending = self.secure.take(data)
            self.out += more
        elif self.port == 80:
            self.asked += data
            if b"\r\n\r\n" in self.asked and not self.ending:
                self.out, self.ending = answer(self.asked)
        elif self.port == 53:
            self.asked += data
            length = int.from_bytes(self.asked[:2], "big")
            if len(self.asked) >= length + 2 > 2 and not self.out:
                self.out, self.ending = self.tcp.name_server(self.asked[2:length + 2])
        elif self.port == 5:
            self.send(RESET | CONFIRM)
            self.tcp.forget(self, "broken off")

    def send_more(self):
        while True:
            at = ahead(self.next, self.first) - 1
            space = self.room - ahead(self.next, self.confirmed)
            data = self.out[at:at + min(self.size, max(space, 0))]
            end = self.ending and at + len(data) == len(self.out)
            if at > len(self.out) or not data and not end:
                return
            self.send(CONFIRM | PUSH | (END if end else 0), None, data)
            self.next = (self.next + len(data) + end) % 2 ** 32

    def tick(self):
        """Sends again what was not confirmed for a while."""
        if not self.connected:
            if time.time() - self.moved > .1:
                self.moved = time.time()
                self.start()
        elif self.confirmed != self.next and self.port != 20 \
                and time.time() - self.moved > .1:
            self.next, self.moved = self.confirmed, time.time()
            self.send_more()
        elif not self.room and self.port != 20 \
                and time.time() - self.moved > .1 and self.next != self.last():
            self.moved = time.time()
            self.send(CONFIRM, (self.confirmed - 1) % 2 ** 32)      # asks for room


class Tcp:
    """send_packet(protocol, data, source, to) sends an IP packet; sum_ makes its checksum."""
    def __init__(self, send_packet, sum_):
        self.send_packet, self.sum = send_packet, sum_
        self.peers, self.wrong = {}, []
        self.how, self.got = "none", 0      # how the last connection went away, and its text
        self.trouble, self.lose, self.starts = 0, 0, 0
        self.held_in = self.held_out = None
        self.random = random.Random(2)

    def forget(self, peer, how):
        self.peers.pop(peer.key, None)
        self.how, self.got = how, peer.got

    def send(self, key, flags, number, confirms, window, data=b"", options=b"", damage=False):
        to_port, port, source, to = key
        segment = struct.pack("!HHIIHHHH", port, to_port, number % 2 ** 32, confirms,
                              (20 + len(options)) // 4 << 12 | flags, window, 0, 0) + options + data
        check = self.sum(TCP, segment, source, to) ^ (0x100 if damage else 0)
        segment = segment[:16] + struct.pack("!H", check) + segment[18:]
        self.pass_on("held_out", segment, lambda s: self.send_packet(TCP, s, source, to))

    def pass_on(self, held, segment, deliver):
        """Everything goes through here, in both directions."""
        fate = self.random.randrange(100) if self.trouble else 100
        late = getattr(self, held)
        setattr(self, held, None)
        if fate < self.trouble:                                 # lost
            pass
        elif fate < 2 * self.trouble:                           # twice
            deliver(segment)
            deliver(segment)
        elif fate < 3 * self.trouble:                           # damaged
            at = self.random.randrange(len(segment))
            deliver(segment[:at] + bytes([segment[at] ^ 0x40]) + segment[at + 1:])
        elif fate < 4 * self.trouble and not late:              # after the next one
            setattr(self, held, (segment, deliver))
        else:
            deliver(segment)
        if late:
            late[1](late[0])

    def arrived(self, segment, source, to):
        def deliver(data):
            if not self.sum(TCP, data, source, to):
                self.receive(data, source, to)
            elif not self.trouble:
                self.wrong.append("has a wrong checksum")
        self.pass_on("held_in", segment, deliver)

    def receive(self, segment, source, to):
        port, to_port, number, confirms, bits, window = struct.unpack("!HHIIHH", segment[:16])
        size, flags = (bits >> 12) * 4, bits & 63
        key, data = (port, to_port, to, source), segment[size:]
        if data and self.lose:
            self.lose -= 1
            return
        if flags & START:
            self.starts += 1
        if to_port == 4:
            return
        peer = self.peers.get(key)
        if peer:
            peer.receive(flags, number, confirms, window, data)
        elif flags & RESET:
            pass
        elif flags & START and to_port in PORTS:
            option = segment[20:24]
            if option != b"\2\4" + struct.pack("!H", 1460):
                self.wrong.append("does not say how long segments can be")
            self.peers[key] = peer = Peer(self, key, number, 1460)
            peer.start()
        elif flags & CONFIRM:
            self.send(key, RESET, confirms, 0, 0)
        else:
            self.send(key, RESET | CONFIRM, 0, (number + len(data) + 1) % 2 ** 32, 0)

    def tick(self):
        for peer in list(self.peers.values()):
            peer.tick()

    def order(self, what, value):
        """What a test wants. Returns an answer, or nothing."""
        if what == "tcp-trouble":   # percent of the segments for each kind of trouble
            self.trouble = int(value)
            for late in self.held_in, self.held_out:
                if late:
                    late[1](late[0])
            self.held_in = self.held_out = None
        elif what == "tcp-lose":    # so many of the next ones with text
            self.lose = int(value)
        elif what == "tcp-wrong?":
            answer = ", ".join(sorted(set(self.wrong))) or "nothing wrong"
            self.wrong = []
            return answer
        elif what == "tcp-how?":
            return self.how
        elif what == "tcp-got?":
            return str(self.got)
        elif what == "tcp-forget":      # as if it had been switched off and on
            self.peers = {}
        elif what == "tcp-open?":
            return str(len(self.peers))
        elif what == "tcp-starts?":     # since the last time
            count, self.starts = self.starts, 0
            return str(count)
        elif what == "tcp-bad" and self.peers:      # none of these may change anything
            peer = list(self.peers.values())[-1]
            peer.send(CONFIRM, None, b"damaged", damage=True)
            peer.send(RESET, peer.next + 1)                     # close, but wrong
            peer.send(RESET, peer.next + 100000)
            peer.send(START, 1234)
            peer.send(0, None, b"confirms nothing")
            peer.send(CONFIRM, peer.next + 200000, b"far too late")
            peer.send(CONFIRM, peer.next - 5, b"old")
            self.send(peer.key, CONFIRM, peer.next, peer.expected + 5000, 100, b"what?")
        elif what == "tcp-random" and self.peers:   # with the right checksum, so all is read
            peer = list(self.peers.values())[-1]
            to_port, port, source, to = peer.key
            for i in range(int(value)):
                data = self.random.randbytes(self.random.randrange(60))
                number = peer.next + self.random.choice([0, 0, 1, -3, 40, 32768, 1 << 31])
                bits = self.random.choice([5, 5, 5, 6, 8, 15, 0]) << 12 | \
                    self.random.choice([16, 16, 16, 17, 24, 2, 18, 0, 63])
                segment = struct.pack("!HHIIHHHH", port, to_port, number % 2 ** 32,
                                      (peer.expected + self.random.choice([0, 0, 1, -1, 99]))
                                      % 2 ** 32, bits, self.random.randrange(65536), 0, 0) + data
                check = self.sum(TCP, segment, source, to)
                self.send_packet(TCP, segment[:16] + struct.pack("!H", check) + segment[18:],
                                 source, to)
        return None
