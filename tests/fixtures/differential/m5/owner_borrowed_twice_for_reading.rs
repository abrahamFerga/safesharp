#![allow(unused, non_snake_case)]
struct Pair { A: i32, B: i32 }
impl Pair { fn Sum(&self) -> i32 { self.A + self.B } }
fn Read(a: &Pair, b: &Pair, c: &i32) -> i32 { a.A * 100 + b.B * 10 + *c }
fn main() {
    let pair = Pair { A: 3, B: 4 };
    let first = &pair;
    let second = first;
    let field = &second.A;
    let result = Read(first, &pair, field) + pair.Sum() + first.Sum();
    println!("{}", result);
    std::process::exit(result % 100);
}
