#ifndef PKTRIGGERCORD_NATIVE_COMPAT_DIRENT_H
#define PKTRIGGERCORD_NATIVE_COMPAT_DIRENT_H
/*
 * pslr.c includes dirent.h, but does not use directory enumeration.
 * The Windows DLL build only needs this compatibility header to satisfy
 * that unused include; the POSIX transports are not compiled.
 */
#endif
