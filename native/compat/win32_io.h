#ifndef PKTRIGGERCORD_NATIVE_COMPAT_WIN32_IO_H
#define PKTRIGGERCORD_NATIVE_COMPAT_WIN32_IO_H
#include <io.h>
#include <BaseTsd.h>
#define ssize_t SSIZE_T
#define open _open
#define read _read
#define lseek _lseek
#endif
