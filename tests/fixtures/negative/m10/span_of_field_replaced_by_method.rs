#![allow(unused, non_snake_case)]
struct Box1 { items: Box<[i32]> }
impl Box1 {
    fn show(&mut self) -> &mut [i32] { &mut self.items[..] }
    fn replace(&mut self) { self.items = Box::new([2]); }
}
fn run() -> i32 {
    let mut b = Box1 { items: Box::new([1]) };
    let span = b.show();
    b.replace();
    span[0]
}
fn main() { std::process::exit(run()); }
