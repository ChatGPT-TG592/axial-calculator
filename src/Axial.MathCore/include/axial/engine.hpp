// Axial Math Core — engine API (C++) and stable C ABI
#pragma once

#include <string>

#include "axial/axial_config.hpp"
#include "axial/errors.hpp"
#include "axial/json.hpp"
#include "axial/parser.hpp"
#include "axial/value.hpp"
#include "axial/vm.hpp"
#include "axial/linear_system.hpp"

namespace axial {

struct EvalOptions {
    AngleMode angle = AngleMode::Deg;
    std::vector<std::pair<std::string, Value>> vars;
};

struct EvalResult {
    bool ok = false;
    bool exact = false;
    Value value;
    std::string text;             // engine display text
    AxialError err;
    int parensFixed = 0;          // automatically closed parentheses
};

// Full pipeline: tokenize → parse → compile → run. Never aborts.
EvalResult engineEval(const std::string& src, const EvalOptions& opts);

// Linear system solving via C ABI
struct LinearSystemInput {
    const char* eq1;              // "a1,b1,c1"  (a1*x + b1*y = c1)
    const char* eq2;              // "a2,b2,c2"
    const char* xVar;             // optional, default "x"
    const char* yVar;             // optional, default "y"
    const char* method;           // "auto" | "substitution" | "equating" | "addition"
};

struct LinearSystemOutput {
    bool ok;
    int status;                   // 0=Unique, 1=NoSolution, 2=Infinite, 3=Uncertain
    const char* errorKind;
    int errorPos;
    const char* errorToken;
    const char* errorMessage;
    const char* errorHint;
    const char* x;                // solution x as string
    const char* y;                // solution y as string
    const char* stepsJson;        // JSON array of steps
};

}  // namespace axial

// ---------------------------------------------------------------- C ABI
// Caller frees returned strings with axial_free(char*).
#ifdef __cplusplus
extern "C" {
#endif

AXIAL_API const char* axial_version(void);
// Evaluates an expression. options_json may be NULL/"" for defaults:
//   {"angle":"deg"|"rad"|"gon", "vars":{"x":3.5,"y":"1/2"}}
// Returns JSON result (never NULL):
//   {"ok":true,"exact":true,"text":"1/2","approx":0.5,"kind":"rational",
//    "parensFixed":0}
//   {"ok":false,"error":{"kind":"DivideByZero","pos":4,"token":"/",
//                        "message":"...","hint":"..."}}
AXIAL_API char* axial_eval(const char* text, const char* options_json);
AXIAL_API void axial_free(char* p);

// Linear equation system solvers (exact rational arithmetic)
// Input: eq1="a1,b1,c1", eq2="a2,b2,c2"  meaning a1*x + b1*y = c1
// method: "auto" | "substitution" (Einsetzungsverfahren) | "equating" (Gleichsetzungsverfahren) | "addition" (Additionsverfahren)
// Returns JSON with ok, status, x, y, steps[]
AXIAL_API char* axial_solve_linear_system(const char* eq1, const char* eq2,
                                          const char* xVar, const char* yVar,
                                          const char* method);
AXIAL_API char* axial_solve_linear_system_json(const char* input_json);
// Separate method calls for learning mode
AXIAL_API char* axial_solve_substitution(const char* eq1, const char* eq2,
                                         const char* xVar, const char* yVar);
AXIAL_API char* axial_solve_equating(const char* eq1, const char* eq2,
                                     const char* xVar, const char* yVar);
AXIAL_API char* axial_solve_addition(const char* eq1, const char* eq2,
                                     const char* xVar, const char* yVar);

#ifdef __cplusplus
}
#endif