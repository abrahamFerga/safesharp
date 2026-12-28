namespace SafeSharp.IntegrationTests;

/// <summary>
/// The functions of Windows that a program with sockets and threads declares, in C for Linux. It ends the program with 99 if the runtime
/// passes something that Windows would not take, and writes to the standard error if a socket is still open at the end. One call of
/// connecting can fail: <c>FAKE_SOCKETS</c> has its name and the error.
/// </summary>
internal static class FakeWinsock
{
    public const string Source = """
        #define _GNU_SOURCE
        #include <errno.h>
        #include <fcntl.h>
        #include <limits.h>
        #include <poll.h>
        #include <pthread.h>
        #include <stdatomic.h>
        #include <stdio.h>
        #include <stdlib.h>
        #include <string.h>
        #include <sys/syscall.h>
        #include <sys/time.h>
        #include <unistd.h>

        static void broken(const char *what) { dprintf(2, "fake: %s\n", what); _exit(99); }
        #define REQUIRE(condition) do { if (!(condition)) broken(#condition); } while (0)

        /* A socket of Windows is a multiple of four. */
        typedef long long SOCKET_;
        static SOCKET_ socket_of(long descriptor) { return (descriptor + 1) * 4; }
        static int descriptor_of(SOCKET_ socket) { REQUIRE(socket >= 4 && socket % 4 == 0 && socket < 100000); return (int)(socket / 4 - 1); }

        static __thread int last_error;
        static atomic_int open_sockets, is_started;
        static int pending[25000]; /* What connecting gave at once: Windows says so later. */

        static int fail(int again)
        {
            switch (errno)
            {
                case EAGAIN: case EINPROGRESS: last_error = again; break;
                case ECONNREFUSED: last_error = 10061; break;
                case ECONNRESET: last_error = 10054; break;
                case EPIPE: last_error = 10053; break;
                case ENOTCONN: last_error = 10057; break;
                case EADDRINUSE: last_error = 10048; break;
                default: dprintf(2, "fake: errno %d\n", errno); last_error = 10022; break;
            }

            return -1;
        }

        /* Whether FAKE_SOCKETS is "name=code", and the code. */
        static int scripted(const char *name, int *code)
        {
            const char *script = getenv("FAKE_SOCKETS");
            size_t length = strlen(name);
            if (script == NULL || strncmp(script, name, length) != 0 || script[length] != '=') return 0;
            *code = atoi(script + length + 1);
            return 1;
        }
        static int fails(const char *name) { return scripted(name, &last_error); }

        int f_start(short version, void *information) __asm__("WSAStartup");
        int f_start(short version, void *information) { REQUIRE(version == 0x0202 && information != NULL); memset(information, 0x55, 408); if (fails("start")) return last_error; is_started = 1; return 0; }

        int f_error(void) __asm__("WSAGetLastError");
        int f_error(void) { return last_error; }

        SOCKET_ f_socket(int family, int type, int protocol, void *information, int group, int flags) __asm__("WSASocketW");
        SOCKET_ f_socket(int family, int type, int protocol, void *information, int group, int flags)
        {
            REQUIRE(is_started && family == 2 && type == 1 && protocol == 6 && information == NULL && group == 0 && flags == 0x81);
            if (fails("socket")) return -1;
            long descriptor = syscall(SYS_socket, 2, 1 | O_CLOEXEC, 6);
            if (descriptor < 0) return fail(10022);
            open_sockets++;
            pending[descriptor] = 0;
            return socket_of(descriptor);
        }

        int f_close(SOCKET_ socket) __asm__("closesocket");
        int f_close(SOCKET_ socket) { int result = close(descriptor_of(socket)); REQUIRE(result == 0); open_sockets--; last_error = 1; return 0; }

        int f_set(SOCKET_ socket, int level, int option, const void *value, int size) __asm__("setsockopt");
        int f_set(SOCKET_ socket, int level, int option, const void *value, int size)
        {
            int number;
            REQUIRE(size == 4);
            memcpy(&number, value, 4);
            char name[40];
            snprintf(name, sizeof name, "option%d.%d", level, option);
            if (fails(name)) return -1;
            if (level == 6 && option == 1 && number == 1) return syscall(SYS_setsockopt, descriptor_of(socket), 6, 1, &number, 4) == 0 ? 0 : fail(10022);
            REQUIRE(level == 0xFFFF && (option == 0x1005 || option == 0x1006) && number > 0);
            struct timeval limit = { number / 1000, number % 1000 * 1000 };
            return syscall(SYS_setsockopt, descriptor_of(socket), 1, option == 0x1006 ? 20 : 21, &limit, sizeof limit) == 0 ? 0 : fail(10022);
        }

        int f_get(SOCKET_ socket, int level, int option, int *value, int *size) __asm__("getsockopt");
        int f_get(SOCKET_ socket, int level, int option, int *value, int *size)
        {
            REQUIRE(level == 0xFFFF && option == 0x1007 && *size == 4);
            if (fails("getsockopt")) return -1;
            if (scripted("pending", value)) return 0;
            int descriptor = descriptor_of(socket);
            int error = pending[descriptor];
            pending[descriptor] = 0;
            unsigned int length = 4;
            if (error == 0) REQUIRE(syscall(SYS_getsockopt, descriptor, 1, 4, &error, &length) == 0);
            *value = 0;
            if (error != 0) { int before = last_error; errno = error; fail(10022); *value = last_error; last_error = before; }
            return 0;
        }

        int f_mode(SOCKET_ socket, int command, int *value) __asm__("ioctlsocket");
        int f_mode(SOCKET_ socket, int command, int *value)
        {
            REQUIRE(command == (int)0x8004667E && (*value == 0 || *value == 1));
            if (fails(*value ? "nonblocking" : "blocking")) return -1;
            return fcntl(descriptor_of(socket), F_SETFL, *value ? O_NONBLOCK : 0) == 0 ? 0 : fail(10022);
        }

        int f_bind(SOCKET_ socket, const void *address, int size) __asm__("bind");
        int f_bind(SOCKET_ socket, const void *address, int size) { REQUIRE(size == 16); return syscall(SYS_bind, descriptor_of(socket), address, 16) == 0 ? 0 : fail(10022); }

        int f_listen(SOCKET_ socket, int length) __asm__("listen");
        int f_listen(SOCKET_ socket, int length) { REQUIRE(length == INT_MAX); return syscall(SYS_listen, descriptor_of(socket), length) == 0 ? 0 : fail(10022); }

        int f_name(SOCKET_ socket, void *address, int *size) __asm__("getsockname");
        int f_name(SOCKET_ socket, void *address, int *size) { REQUIRE(*size == 16); return syscall(SYS_getsockname, descriptor_of(socket), address, size) == 0 ? 0 : fail(10022); }

        SOCKET_ f_accept(SOCKET_ listener, void *address, void *size) __asm__("accept");
        SOCKET_ f_accept(SOCKET_ listener, void *address, void *size)
        {
            REQUIRE(address == NULL && size == NULL);
            int mode = fcntl(descriptor_of(listener), F_GETFL) & O_NONBLOCK; /* A connection inherits it. */
            long descriptor = syscall(SYS_accept4, descriptor_of(listener), NULL, NULL, mode | O_CLOEXEC);
            if (descriptor < 0) return fail(10035);
            open_sockets++;
            pending[descriptor] = 0;
            return socket_of(descriptor);
        }

        struct request { SOCKET_ socket; short events; short occurred; };
        int f_poll(struct request *request, int count, int milliseconds) __asm__("WSAPoll");
        int f_poll(struct request *request, int count, int milliseconds)
        {
            REQUIRE(count == 1 && request->events == 0x100);
            struct pollfd real = { descriptor_of(request->socket), POLLIN, 0 };
            int result = poll(&real, 1, milliseconds);
            return result < 0 ? fail(10022) : result;
        }

        /* Without waiting it only starts, also if the answer is there at once. */
        int f_connect(SOCKET_ socket, const void *address, int size) __asm__("connect");
        int f_connect(SOCKET_ socket, const void *address, int size)
        {
            int descriptor = descriptor_of(socket);
            REQUIRE(size == 16 && (fcntl(descriptor, F_GETFL) & O_NONBLOCK) != 0);
            int code;
            if (scripted("connect", &code))
            {
                last_error = code;
                if (code != 0) return -1;
                REQUIRE(fcntl(descriptor, F_SETFL, 0) == 0 && syscall(SYS_connect, descriptor, address, 16) == 0 && fcntl(descriptor, F_SETFL, O_NONBLOCK) == 0);
                return 0;
            }

            if (syscall(SYS_connect, descriptor, address, 16) != 0 && errno != EINPROGRESS) pending[descriptor] = errno;
            last_error = 10035;
            return -1;
        }

        struct set { unsigned int count; SOCKET_ sockets[1]; };
        struct limit { int seconds, microseconds; };
        int f_select(int unused, struct set *readable, struct set *writable, struct set *unusual, const struct limit *limit) __asm__("select");
        int f_select(int unused, struct set *readable, struct set *writable, struct set *unusual, const struct limit *limit)
        {
            (void)unused;
            REQUIRE(readable == NULL && writable->count == 1 && unusual->count == 1 && writable->sockets[0] == unusual->sockets[0]);
            REQUIRE(limit->seconds >= 0 && limit->microseconds >= 0 && limit->microseconds < 1000000);
            int descriptor = descriptor_of(writable->sockets[0]);
            struct pollfd real = { descriptor, POLLOUT, 0 };
            if (fails("select")) return -1;
            int code;
            int is_scripted = scripted("pending", &code);
            int result = is_scripted || pending[descriptor] != 0 ? 1 : poll(&real, 1, limit->seconds * 1000 + limit->microseconds / 1000);
            int failed = is_scripted || pending[descriptor] != 0 || (real.revents & (POLLERR | POLLHUP)) != 0;
            writable->count = result > 0 && !failed;
            unusual->count = result > 0 && failed;
            return result < 0 ? fail(10022) : result;
        }

        int f_receive(SOCKET_ socket, void *bytes, int count, int flags) __asm__("recv");
        int f_receive(SOCKET_ socket, void *bytes, int count, int flags)
        {
            REQUIRE(flags == 0 && count > 0 && (fcntl(descriptor_of(socket), F_GETFL) & O_NONBLOCK) == 0);
            long result = syscall(SYS_recvfrom, descriptor_of(socket), bytes, count, 0, NULL, NULL);
            return result < 0 ? fail(10060) : (int)result;
        }

        int f_send(SOCKET_ socket, const char *bytes, int count, int flags) __asm__("send");
        int f_send(SOCKET_ socket, const char *bytes, int count, int flags)
        {
            REQUIRE(flags == 0 && count > 0 && (fcntl(descriptor_of(socket), F_GETFL) & O_NONBLOCK) == 0);
            for (int sent = 0; sent < count;)
            {
                long result = syscall(SYS_sendto, descriptor_of(socket), bytes + sent, count - sent, 0x4000 /* MSG_NOSIGNAL */, NULL, 0);
                if (result < 0) return fail(10060);
                sent += (int)result;
            }

            return count;
        }

        int f_shutdown(SOCKET_ socket, int how) __asm__("shutdown");
        int f_shutdown(SOCKET_ socket, int how) { REQUIRE(how == 1); return syscall(SYS_shutdown, descriptor_of(socket), 1) == 0 ? 0 : fail(10022); }

        __attribute__((destructor)) static void at_end(void) { if (open_sockets != 0) dprintf(2, "%d sockets are open\n", open_sockets); }

        /* The rest of the system, as far as these programs need it. */
        void *GetStdHandle(int device) { return (void *)(long)-device; }
        int WriteFile(void *handle, const void *bytes, unsigned int count, unsigned int *written, void *overlapped)
        {
            REQUIRE(handle == (void *)11 && bytes != NULL && count == 0 && overlapped == NULL);
            *written = 0;
            return 1;
        }
        int CloseHandle(void *handle) { free(handle); return 1; }
        unsigned int GetLastError(void) { return 0; }
        int ReadFile(void *a, void *b, unsigned int c, unsigned int *d, void *e) { (void)a; (void)b; (void)c; (void)d; (void)e; broken("ReadFile"); return 0; }
        int _get_doserrno(unsigned int *value) { *value = 0; return 0; }
        int _setmode(int descriptor, int mode) { (void)descriptor; REQUIRE(mode == 0x8000); return 0x4000; }
        int SetThreadStackGuarantee(unsigned int *size) { (void)size; return 1; }
        int _write(int descriptor, const void *bytes, unsigned int count) { return (int)write(descriptor, bytes, count); }
        int _read(int descriptor, void *bytes, unsigned int count) { return (int)read(descriptor, bytes, count); }

        struct thread { pthread_t thread; unsigned int (*start)(void *); void *argument; };
        static void *run(void *thread) { ((struct thread *)thread)->start(((struct thread *)thread)->argument); return NULL; }
        unsigned long _beginthreadex(void *security, unsigned int stack, unsigned int (*start)(void *), void *argument, unsigned int flags, unsigned int *id)
        {
            (void)security; (void)stack; (void)flags; (void)id;
            struct thread *thread = malloc(sizeof *thread);
            thread->start = start;
            thread->argument = argument;
            REQUIRE(pthread_create(&thread->thread, NULL, run, thread) == 0);
            return (unsigned long)thread;
        }
        unsigned int WaitForSingleObject(void *handle, unsigned int milliseconds)
        {
            REQUIRE(milliseconds == 0xFFFFFFFF && pthread_join(((struct thread *)handle)->thread, NULL) == 0);
            return 0;
        }
        void Sleep(unsigned int milliseconds) { usleep(milliseconds == 0xFFFFFFFF ? 1000000 : milliseconds * 1000); }
        static pthread_mutex_t mutex = PTHREAD_MUTEX_INITIALIZER; /* One for all: no program holds two. */
        void AcquireSRWLockExclusive(void *lock) { (void)lock; pthread_mutex_lock(&mutex); }
        void ReleaseSRWLockExclusive(void *lock) { (void)lock; pthread_mutex_unlock(&mutex); }

        """;
}
