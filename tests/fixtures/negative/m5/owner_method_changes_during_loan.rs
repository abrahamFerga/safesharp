#![allow(unused, non_snake_case)]
struct Counter { Count: i32 }
impl Counter { fn Next(&mut self) { self.Count += 1; } }
fn main() {
    let mut counter = Counter { Count: 0 };
    let r = &counter.Count;
    counter.Next();
    std::process::exit(*r);
}
