#include <stdlib.h>

/*
 * Release heap buffers returned by upstream PkTriggerCord APIs from the same
 * CRT instance that allocated them inside this DLL.
 */
void __cdecl pktriggercord_free(void *allocation)
{
    free(allocation);
}
