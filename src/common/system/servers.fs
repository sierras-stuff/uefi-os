\ Talking to servers. These words are the same in the kernel and in processes, because what they use is
\ there a word and here a service.

\ Waits for the answer. If the server had an error, it is thrown here. The text of the answer stays until the next message, or
\ in a process until the next service that returns a text. For processes, this is a service of its own (kernel/system/direct.fs).
: ask-server  ( text length code server -- text length code ) true post-message await-answer ;
: tell-server ( text length code server -- ) false post-message drop ;   \ This does not wait.

\ What a server does with each message: "text length code -- text length code". An error there is
\ reported, and goes to whoever has asked. The server goes on.
: serve-message { xt -- }
  wait-message xt catch ?dup if >r drop 2drop r> refuse-message else answer-message then ;
: serve-messages { xt -- } begin xt serve-message again ;

export ask-server tell-server serve-message serve-messages
