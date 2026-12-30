\ Requests to the server for the network. The code of a message says which one it is. Its text begins with
\ numbers, 8 bytes each, and the rest is data. The answer has a text and a number in place of the code.
\
\ The server must not wait, as others need it, too. If something is not ready yet, it answers LATER-CODE,
\ and has not changed anything that matters. Whoever has asked sends the same request again.

0 enum: net-need net-status net-place net-look-up net-query net-echo net-echoed
7 enum: net-open-udp net-close-udp net-send-udp net-receive-udp
11 enum: net-open-tcp net-opened net-close-tcp net-send-tcp net-receive-tcp
16 constant request-kinds
-2 constant later-code                   \ None of the other answers is negative.

1472 constant max-message                \ of UDP
2040 constant max-chunk                  \ of a connection, in one request: a message without its number

\ Sockets and connections are known by their handles, which are never used again. The last bits say which
\ place in a table it is.
16 constant max-connections   8 constant max-sockets
max-connections max-sockets + constant max-handles
32 constant handle-step
: handle-place ( handle -- n ) handle-step mod ;
