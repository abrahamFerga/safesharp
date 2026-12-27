# Contributing

- **Report a problem:** open an issue with the smallest program that shows it, what .NET does, what the native program does, and the output of `safesharp --version`.
- **Before a larger change,** open an issue. The language grows only by what an example needs, and each such change has a decision in [docs/decisions](docs/decisions/README.md) before the code.
- **Build and test** as in the [README](README.md#build-and-test). The tests need `rustc` 1.92.0. Every change needs a test, and both systems must pass in CI.
- **Code or tests from other projects** need their origin, commit and license, see [docs/05-references.md](docs/05-references.md).

Contributions are under the [MIT license](LICENSE) of this project.
