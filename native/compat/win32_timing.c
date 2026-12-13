/*
 * Windows implementations for the small legacy timing API used by upstream.
 * This keeps the upstream RAD10 compatibility files out of the MSVC build.
 */
#include <winsock2.h>
#include <windows.h>
#include <time.h>
#include "tdbtimes.h"

int gettimeofday(struct timeval *value, void *timezone)
{
    FILETIME file_time;
    ULARGE_INTEGER ticks;
    const ULONGLONG windows_to_unix_epoch = 116444736000000000ULL;

    (void)timezone;
    if (value == NULL) {
        return -1;
    }

    GetSystemTimeAsFileTime(&file_time);
    ticks.LowPart = file_time.dwLowDateTime;
    ticks.HighPart = file_time.dwHighDateTime;
    ticks.QuadPart -= windows_to_unix_epoch;

    value->tv_sec = (long)(ticks.QuadPart / 10000000ULL);
    value->tv_usec = (long)((ticks.QuadPart % 10000000ULL) / 10ULL);
    return 0;
}

void usleep(int microseconds)
{
    if (microseconds > 0) {
        Sleep(((DWORD)microseconds + 999U) / 1000U);
    }
}

clock_t times(struct tms *buffer)
{
    clock_t elapsed = clock();
    if (buffer != NULL) {
        buffer->tms_utime = elapsed;
        buffer->tms_stime = 0;
        buffer->tms_cutime = 0;
        buffer->tms_cstime = 0;
    }
    return elapsed;
}
