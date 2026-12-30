\ Which blocks of the data disk are free. That is not on the disk, as it follows from the catalog. So no block
\ can be lost. There is a byte for each block, which is 1 if it is taken.

0 value block-map
0 value next-block                       \ where the search for free ones begins

: take-blocks { start count -- } \ They must be free.
  start contents-start disk-blocks within  count 1 disk-blocks start - 1+ within and 0= if bad-data then
  block-map start + count 1 scan nip if bad-data then
  block-map start + count 1 fill ;
: release-blocks ( start count -- ) swap block-map + swap erase ;

: each-place { record xt -- } \ xt: start count --
  record record-places w@ 0 ?do i record place-of dup l@ swap 4 + l@ xt execute loop ;

: free-run { from | rest -- start count } \ the next free blocks from there on; the count can be 0
  block-map from + disk-blocks from - 0 scan to rest
  dup rest 1 scan nip rest swap -  swap block-map - swap ;
\ In one piece if possible
: whole-place? { wanted from | start count -- flag }
  begin
    from free-run to count to start
    count wanted >= if start wanted add-place  start wanted + to next-block  true exit then
    start count + to from
  count 0= until false ;
: find-places { wanted | at count -- } \ adds them to the new record
  wanted 0= if exit then
  wanted next-block whole-place? if exit then
  wanted contents-start whole-place? if exit then
  contents-start to at
  begin
    at free-run to count to at
    count 0= abort" the data disk is full"
    at count wanted min add-place
    count +to at  count negate +to wanted
  wanted 0> 0= until ;

\ Moves contents, or a part of them that begins with a block. XT is DRIVE-READ or DRIVE-WRITE.
: move-contents { address bytes offset record xt | start size -- }
  record record-places w@ 0 ?do
    i record place-of dup l@ to start  4 + l@ block-bytes * to size
    offset size < if
      size offset - bytes min to size
      size if address size  start block-bytes * offset + sector-bytes /  data-drive xt execute then
      size +to address  size negate +to bytes  0 to offset
    else size negate +to offset then
  loop  bytes if bad-data then ;
