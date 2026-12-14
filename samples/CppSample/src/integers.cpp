// rules: RKCPP011
#include <fake_std.h>

#define WIDTH_TYPE int

// @RKCPP011
int Count();
int32_t CountExact();
// @RKCPP011
unsigned long long Big();
long double Precise();
// @RKCPP011
void Take(short value, char letter);
size_t Length();
// @RKCPP011
using Score = long;
// @RKCPP011
void Bytes(unsigned char* data);

class Calculator
{
public:
    virtual ~Calculator() = default;
    // @RKCPP011
    virtual int Compute(int input) = 0;
};

class FastCalculator final : public Calculator
{
public:
    int Compute(int input) override;
};

struct Counter
{
    Counter& operator++();
    Counter operator++(int);
};

int main(int argc, char** argv)
{
    // @RKCPP011
    const auto scaled = static_cast<unsigned>(argc);
    (void)argv;
    (void)scaled;
    return 0;
}
