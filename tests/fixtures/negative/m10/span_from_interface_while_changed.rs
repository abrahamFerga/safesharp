#![allow(unused, non_snake_case)]
trait Source { fn read(&self) -> &[i32]; fn change(&mut self) -> &mut [i32]; }
struct Numbers { items: Box<[i32]> }
impl Source for Numbers {
    fn read(&self) -> &[i32] { &self.items }
    fn change(&mut self) -> &mut [i32] { &mut self.items }
}
fn run() -> i32 {
    let mut source: Box<dyn Source> = Box::new(Numbers { items: Box::new([1, 2]) });
    let span = source.read();
    source.change()[0] = 3;
    span[0]
}
fn main() { std::process::exit(run()); }
