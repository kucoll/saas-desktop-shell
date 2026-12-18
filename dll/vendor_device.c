#include <windows.h>
#include <stdio.h>
#include <stdlib.h>

__declspec(dllexport) int __stdcall Vendor_ReadIdCard(char* outBuffer, int bufferSize) {
    if (!outBuffer || bufferSize < 16) return -2;
    srand(GetTickCount());
    int num = 10000000 + (rand() * 32767 + rand()) % 89999999;
    snprintf(outBuffer, bufferSize, "%010d", num);
    return 0;
}

__declspec(dllexport) int __stdcall Vendor_ReadIcCard(char* outBuffer, int bufferSize) {
    if (!outBuffer || bufferSize < 64) return -2;
    srand(GetTickCount() + 99);
    unsigned int uid = (rand() << 16) | rand();
    double balance = (rand() % 50000) / 100.0;
    snprintf(outBuffer, bufferSize, "{\"uid\":\"%08X\",\"sector\":1,\"balance\":%.2f}", uid, balance);
    return 0;
}
