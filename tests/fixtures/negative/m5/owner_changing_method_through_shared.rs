#![allow(unused, non_snake_case)]
struct Counter { count: i32 }
impl Counter { fn Next(&mut self) -> i32 { self.count += 1; self.count } }
fn Use(counter: &Counter) -> i32 { counter.Next() }
fn main() {
    let mut counter = Counter { count: 0 };
    std::process::exit(Use(&counter));
}
