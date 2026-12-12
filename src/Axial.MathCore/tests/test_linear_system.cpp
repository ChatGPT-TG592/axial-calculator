// Axial Math Core — linear system solving tests
#include "testkit.hpp"

#include "axial/linear_system.hpp"

using namespace axial;

namespace {

Rational r(int64_t n, int64_t d = 1) {
    Rational out;
    std::string err;
    if (!Rational::make(BigInt::fromInt64(n), BigInt::fromInt64(d), out, err)) {
        return Rational::zero();
    }
    return out;
}

bool ratEq(const Rational& a, const Rational& b) {
    return a.num == b.num && a.den == b.den;
}

void checkSolution(const LinearSystemResult& res, const Rational& expX, const Rational& expY) {
    CHECK(res.ok);
    CHECK(res.status == LinearSystemStatus::Unique);
    CHECK(ratEq(res.x, expX));
    CHECK(ratEq(res.y, expY));
    CHECK(res.steps.size() > 0);
}

}  // namespace

// ===== Normalization tests (existing) =====
TEST(linear_system_normalizes_equation) {
    LinearEquation out;
    AxialError error;

    CHECK(normalizeLinearEquation(r(2), r(-3), r(7), out, error));
    CHECK_EQ_STR(out.a.toString(), "2");
    CHECK_EQ_STR(out.b.toString(), "-3");
    CHECK_EQ_STR(out.c.toString(), "7");
    CHECK(error.ok());
}

TEST(linear_system_normalizes_two_equations) {
    LinearSystem out;
    AxialError error;
    LinearEquation first{r(1), r(1), r(5)};
    LinearEquation second{r(2), r(-1), r(4)};

    CHECK(normalizeLinearSystem(first, second, out, error));
    CHECK_EQ_STR(out.first.a.toString(), "1");
    CHECK_EQ_STR(out.first.b.toString(), "1");
    CHECK_EQ_STR(out.first.c.toString(), "5");
    CHECK_EQ_STR(out.second.a.toString(), "2");
    CHECK_EQ_STR(out.second.b.toString(), "-1");
    CHECK_EQ_STR(out.second.c.toString(), "4");
    CHECK(out.inputMode == LinearInputMode::Exact);
}

TEST(linear_system_rejects_degenerate_equation) {
    LinearEquation out;
    AxialError error;

    CHECK(!normalizeLinearEquation(r(0), r(0), r(0), out, error));
    CHECK(error.kind == ErrorKind::Syntax);
    CHECK_EQ_STR(error.message, "Entartete Gleichung");
}

TEST(linear_system_rejects_inconsistent_equation) {
    LinearEquation out;
    AxialError error;

    CHECK(!normalizeLinearEquation(r(0), r(0), r(3), out, error));
    CHECK(error.kind == ErrorKind::Syntax);
    CHECK_EQ_STR(error.message, "Widersprüchliche Gleichung");
}

// ===== Solving method tests =====

// Example: 2x + 3y = 12, 4x - y = 5
// Solution: x = 27/14, y = 19/7
TEST(linear_system_substitution_unique) {
    LinearSystem sys;
    sys.first = {r(2), r(3), r(12)};
    sys.second = {r(4), r(-1), r(5)};
    sys.variables = {"x", "y"};

    LinearSystemResult res;
    CHECK(solveBySubstitution(sys, res));
    checkSolution(res, r(27, 14), r(19, 7));
    // Verify steps contain method "substitution"
    CHECK(res.steps.size() >= 4);
    CHECK(res.steps[0].method == "substitution");
}

TEST(linear_system_equating_unique) {
    LinearSystem sys;
    sys.first = {r(2), r(3), r(12)};
    sys.second = {r(4), r(-1), r(5)};
    sys.variables = {"x", "y"};

    LinearSystemResult res;
    CHECK(solveByEquating(sys, res));
    checkSolution(res, r(27, 14), r(19, 7));
    CHECK(res.steps.size() >= 4);
    CHECK(res.steps[0].method == "equating");
}

TEST(linear_system_addition_unique) {
    LinearSystem sys;
    sys.first = {r(2), r(3), r(12)};
    sys.second = {r(4), r(-1), r(5)};
    sys.variables = {"x", "y"};

    LinearSystemResult res;
    CHECK(solveByAddition(sys, res));
    checkSolution(res, r(27, 14), r(19, 7));
    CHECK(res.steps.size() >= 4);
    CHECK(res.steps[0].method == "addition");
}

// Example: x + y = 10, x = 4 (substitution ideal)
// Solution: x = 4, y = 6
TEST(linear_system_substitution_simple) {
    LinearSystem sys;
    sys.first = {r(1), r(1), r(10)};
    sys.second = {r(1), r(0), r(4)};
    sys.variables = {"x", "y"};

    LinearSystemResult res;
    CHECK(solveBySubstitution(sys, res));
    checkSolution(res, r(4), r(6));
}

// Example: 2x + 3y = 7, 4x - 3y = 5 (addition ideal - y eliminates)
// Solution: x = 2, y = 1
TEST(linear_system_addition_eliminates_y) {
    LinearSystem sys;
    sys.first = {r(2), r(3), r(7)};
    sys.second = {r(4), r(-3), r(5)};
    sys.variables = {"x", "y"};

    LinearSystemResult res;
    CHECK(solveByAddition(sys, res));
    checkSolution(res, r(2), r(1));
}

// No solution: parallel lines
// 2x + 3y = 6, 4x + 6y = 10
TEST(linear_system_no_solution) {
    LinearSystem sys;
    sys.first = {r(2), r(3), r(6)};
    sys.second = {r(4), r(6), r(10)};
    sys.variables = {"x", "y"};

    LinearSystemResult res;
    CHECK(!solveBySubstitution(sys, res));
    CHECK(!res.ok);
    CHECK(res.status == LinearSystemStatus::NoSolution);
    CHECK(res.error.kind == ErrorKind::Domain);
}

// Infinite solutions: same line
// x + y = 3, 2x + 2y = 6
TEST(linear_system_infinite_solutions) {
    LinearSystem sys;
    sys.first = {r(1), r(1), r(3)};
    sys.second = {r(2), r(2), r(6)};
    sys.variables = {"x", "y"};

    LinearSystemResult res;
    CHECK(!solveBySubstitution(sys, res));
    CHECK(!res.ok);
    CHECK(res.status == LinearSystemStatus::InfiniteSolutions);
    CHECK(res.error.kind == ErrorKind::Domain);
}

// Auto-detect picks correct method
TEST(linear_system_auto_detect) {
    // Case 1: one equation has a=0 or b=0 -> substitution
    LinearSystem sys1;
    sys1.first = {r(1), r(0), r(4)};  // x = 4
    sys1.second = {r(1), r(1), r(10)};
    sys1.variables = {"x", "y"};

    LinearSystemResult res1;
    CHECK(solveLinearSystem(sys1, res1));
    CHECK(res1.ok);
    CHECK(ratEq(res1.x, r(4)));
    CHECK(ratEq(res1.y, r(6)));

    // Case 2: both b != 0 -> equating
    LinearSystem sys2;
    sys2.first = {r(2), r(3), r(12)};
    sys2.second = {r(4), r(-1), r(5)};
    sys2.variables = {"x", "y"};

    LinearSystemResult res2;
    CHECK(solveLinearSystem(sys2, res2));
    CHECK(res2.ok);
    CHECK(ratEq(res2.x, r(27, 14)));
    CHECK(ratEq(res2.y, r(19, 7)));
}

// Custom variable names
TEST(linear_system_custom_variables) {
    LinearSystem sys;
    sys.first = {r(2), r(3), r(12)};
    sys.second = {r(4), r(-1), r(5)};
    sys.variables = {"u", "v"};

    LinearSystemResult res;
    CHECK(solveBySubstitution(sys, res));
    checkSolution(res, r(27, 14), r(19, 7));
}
