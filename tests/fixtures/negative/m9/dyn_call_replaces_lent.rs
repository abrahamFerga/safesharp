#![allow(unused)]
trait Shape { fn area(&self) -> i32; fn grow(&mut self, by: i32); }
struct Square { a: i32 }
impl Shape for Square { fn area(&self) -> i32 { self.a * self.a } fn grow(&mut self, by: i32) { self.a += by; } }
struct Rect { w: i32 }
impl Shape for Rect { fn area(&self) -> i32 { self.w } fn grow(&mut self, by: i32) { self.w += by; } }
fn take(s: Box<dyn Shape>) {}
fn main() {}
struct Tree { left: Option<Box<Square>> } impl Shape for Tree { fn area(&self) -> i32 { 0 } fn grow(&mut self, by: i32) { self.left = None; } } fn f(mut t: Tree) -> i32 { let s = t.left.as_ref().unwrap(); t.grow(1); s.a }
