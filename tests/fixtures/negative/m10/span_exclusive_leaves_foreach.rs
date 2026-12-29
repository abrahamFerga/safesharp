fn show(p: &mut [i32]) {
    println!("{}", p.len());
}

fn main() {
    let mut list: Vec<Box<[i32]>> = vec![Box::new([0; 1]), Box::new([0; 2])];
    let mut last: &mut [i32] = &mut [];
    let mut i = 0;
    while i < list.len() {
        let numbers = &mut list[i];
        last = &mut numbers[..];
        i += 1;
    }
    show(last);
}
