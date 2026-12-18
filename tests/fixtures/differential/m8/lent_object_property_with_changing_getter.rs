#![allow(dead_code)]
struct Cell { v: i32, reads: i32 }
impl Cell {
    fn get_p(&mut self) -> i32 { self.reads += 1; self.v }
    fn set_p(&mut self, _value: i32) { }
}
struct Shelf { c: Cell }
impl Shelf {
    fn get(&self) -> &Cell { &self.c }
    fn get_mut(&mut self) -> &mut Cell { &mut self.c }
}
fn main() {
    let mut s = Shelf { c: Cell { v: 0, reads: 0 } };
    let cell = s.get_mut();
    let old = cell.get_p();
    cell.set_p(old + 1);
    std::process::exit(s.c.reads);
}
