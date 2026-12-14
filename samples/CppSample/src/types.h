// rules: RKCPP001 RKCPP008 RKCPP013
#pragma once
#include <fake_std.h>

// @RKCPP008
class Implicit
{
    int32_t _value = 0;

public:
    int32_t Value() const { return _value; }
};

class Explicit
{
private:
    int32_t _value = 0;
};

class Empty
{
};

class FriendFirst
{
    friend class Explicit;

public:
    void Run();
};

struct Plain
{
    int32_t value = 0;
};

class Exposed
{
public:
    // @RKCPP001
    int32_t value = 0;
    static int32_t s_shared;

private:
    int32_t _hidden = 0;
};

class ISink
{
public:
    virtual ~ISink() = default;
    ISink& operator=(const ISink&) = delete;
    virtual void Write(int32_t value) = 0;
};

// @RKCPP013
class Sink
{
public:
    virtual ~Sink() = default;
    virtual void Write(int32_t value) = 0;
};

class HandlerBase
{
public:
    virtual ~HandlerBase() = default;
    virtual void Handle() = 0;

protected:
    int32_t _count = 0;
};

// @RKCPP013
class Handler
{
public:
    virtual void Handle() = 0;
    void Reset() { _count = 0; }

private:
    int32_t _count = 0;
};

// @RKCPP013
class IBroken
{
public:
    virtual void Run() = 0;

private:
    int32_t _state = 0;
};

class Plainly
{
public:
    virtual void Run() {}
};

template <class T>
// @RKCPP008
class Box
{
    T _item;
};

template <class T>
    requires (sizeof(T) > 0)
class Constrained
{
public:
    void Run() {}
};
