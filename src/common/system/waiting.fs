\ Waiting for devices

5000 constant patience-ms
: too-late? ( start -- flag ) uptime swap - patience-ms > ;
: busy-ms { n | start -- } uptime to start  begin uptime start - n > until ;

export too-late? busy-ms
